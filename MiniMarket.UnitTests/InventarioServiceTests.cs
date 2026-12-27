using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Services;

namespace MiniMarket.UnitTests;

public class InventarioServiceTests
{
    private AppDbContext CrearContexto(string baseDatos, int? tiendaId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(baseDatos)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        return new AppDbContext(options, new FakeTenant { TiendaId = tiendaId });
    }

    private async Task<int> CrearProductoAsync(AppDbContext ctx, string nombre, int stock, int minimo = 5)
    {
        await new ProductoService(ctx).CrearAsync(new ProductoGuardarDto
        {
            Nombre = nombre,
            PrecioVenta = 50,
            CostoCompra = 25,
            StockInicial = stock,
            StockMinimo = minimo
        }, "usuario-1");

        return ctx.Productos.Single(p => p.Nombre == nombre).Id;
    }

    private static AjusteInventarioDto Ajuste(
        int productoId, bool esEntrada, int cantidad, string motivo = "Conteo físico")
        => new() { ProductoId = productoId, EsEntrada = esEntrada, Cantidad = cantidad, Motivo = motivo };

    [Theory]
    [InlineData(true, 4, 14)]
    [InlineData(false, -4, 6)]
    public async Task Ajuste_cambia_stock_y_registra_movimiento(bool esEntrada, int cambio, int stockFinal)
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 10);

        var resultado = await new InventarioService(ctx)
            .AjustarAsync(Ajuste(productoId, esEntrada, 4, "  Conteo físico  "), "usuario-1");

        Assert.True(resultado.Exitoso);
        Assert.Equal(stockFinal, ctx.Productos.Single().StockActual);

        var movimiento = ctx.MovimientosInventario.Single(m => m.Motivo != "Stock inicial");
        Assert.Equal(TipoMovimiento.Ajuste, movimiento.Tipo);
        Assert.Equal(cambio, movimiento.Cantidad);
        Assert.Equal(stockFinal, movimiento.StockResultante);
        Assert.Equal("Conteo físico", movimiento.Motivo);
        Assert.Equal("usuario-1", movimiento.UsuarioId);
    }

    [Fact]
    public async Task Salida_no_deja_stock_negativo()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 3);
        var servicio = new InventarioService(ctx);

        var deMas = await servicio.AjustarAsync(Ajuste(productoId, false, 4), "usuario-1");

        Assert.False(deMas.Exitoso);
        Assert.Equal(3, ctx.Productos.Single().StockActual);

        // Sacar exactamente lo que hay sí se permite
        var exacto = await servicio.AjustarAsync(Ajuste(productoId, false, 3), "usuario-1");

        Assert.True(exacto.Exitoso);
        Assert.Equal(0, ctx.Productos.Single().StockActual);
    }

    [Theory]
    [InlineData(4, "")]
    [InlineData(4, "   ")]
    [InlineData(0, "Conteo físico")]
    [InlineData(-4, "Conteo físico")]
    public async Task Rechaza_ajustes_sin_motivo_o_sin_cantidad(int cantidad, string motivo)
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 10);

        var resultado = await new InventarioService(ctx)
            .AjustarAsync(Ajuste(productoId, true, cantidad, motivo), "usuario-1");

        Assert.False(resultado.Exitoso);
        Assert.Equal(10, ctx.Productos.Single().StockActual);
        Assert.Single(ctx.MovimientosInventario.ToList());   // solo el "Stock inicial"
    }

    [Fact]
    public async Task No_ajusta_productos_inactivos()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 10);
        await new ProductoService(ctx).CambiarEstadoAsync(productoId, false);

        var resultado = await new InventarioService(ctx)
            .AjustarAsync(Ajuste(productoId, true, 4), "usuario-1");

        Assert.False(resultado.Exitoso);
        Assert.Contains("inactivo", resultado.Errores[0]);
        Assert.Equal(10, ctx.Productos.Single().StockActual);
    }

    [Fact]
    public async Task No_ajusta_ni_muestra_movimientos_de_otra_tienda()
    {
        var db = Guid.NewGuid().ToString();
        int productoId;

        using (var ctx1 = CrearContexto(db, 1))
        {
            productoId = await CrearProductoAsync(ctx1, "Arroz", 10);
        }

        using (var ctx2 = CrearContexto(db, 2))
        {
            var servicio = new InventarioService(ctx2);
            var resultado = await servicio.AjustarAsync(Ajuste(productoId, true, 4), "usuario-2");

            Assert.False(resultado.Exitoso);
            Assert.Empty(await servicio.ListarMovimientosAsync(null));
            Assert.Empty(await servicio.ListarMovimientosAsync(productoId));
        }

        using (var lectura = CrearContexto(db, 1))
        {
            Assert.Equal(10, lectura.Productos.Single().StockActual);
        }
    }

    [Fact]
    public async Task Filtro_de_stock_bajo_incluye_el_minimo_exacto()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        await CrearProductoAsync(ctx, "Arroz", 6);      // por encima del mínimo (5)
        await CrearProductoAsync(ctx, "Leche", 5);      // justo en el mínimo
        await CrearProductoAsync(ctx, "Pan", 0);        // agotado
        var inactivo = await CrearProductoAsync(ctx, "Queso", 1);
        await new ProductoService(ctx).CambiarEstadoAsync(inactivo, false);

        var lista = await new ProductoService(ctx)
            .ListarAsync(null, null, soloActivos: true, soloStockBajo: true);

        // El más urgente va primero, y el inactivo no aparece
        Assert.Equal(new[] { "Pan", "Leche" }, lista.Select(p => p.Nombre));
    }
}