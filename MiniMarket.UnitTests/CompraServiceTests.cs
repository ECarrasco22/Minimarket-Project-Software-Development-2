using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Services;
using static MiniMarket.Application.Models.CompraDto;

namespace MiniMarket.UnitTests;

public class CompraServiceTests
{
    private AppDbContext CrearContexto(string baseDatos, int? tiendaId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(baseDatos)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        return new AppDbContext(options, new FakeTenant { TiendaId = tiendaId });
    }

    private async Task<int> CrearProductoAsync(AppDbContext ctx, string nombre, decimal precio, int stock)
    {
        await new ProductoService(ctx).CrearAsync(new ProductoGuardarDto
        {
            Nombre = nombre,
            PrecioVenta = precio,
            CostoCompra = precio / 2,
            StockInicial = stock
        }, "usuario-1");

        return ctx.Productos.Single(p => p.Nombre == nombre).Id;
    }

    private async Task<int> CrearSuplidorAsync(AppDbContext ctx, string nombre)
    {
        await new SuplidorService(ctx).CrearAsync(new SuplidorGuardarDto { Nombre = nombre });
        return ctx.Suplidores.Single(s => s.Nombre == nombre).Id;
    }

    // Arma una compra de un solo producto
    private static ConfirmarCompraDto Compra(
        int productoId, int cantidad, decimal costo,
        string? nombreSuplidor = "Distribuidora Caribe", int? suplidorId = null)
        => new()
        {
            SuplidorId = suplidorId,
            NombreSuplidor = nombreSuplidor,
            Items = new() { new ItemCompraDto { ProductoId = productoId, Cantidad = cantidad, CostoUnitario = costo } }
        };

    // Las pruebas van aquí

    [Fact]
    public async Task Compra_aumenta_stock_y_registra_movimiento()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);

        var resultado = await new CompraService(ctx).ConfirmarAsync(Compra(productoId, 5, 30), "usuario-1");

        Assert.True(resultado.Exitoso);
        Assert.Equal(1, resultado.Numero);
        Assert.Equal(150, resultado.Total);

        Assert.Equal(15, ctx.Productos.Single().StockActual);
        Assert.Equal(30, ctx.Productos.Single().CostoCompra);

        var detalle = ctx.DetallesCompra.Single();
        Assert.Equal(5, detalle.Cantidad);
        Assert.Equal(30, detalle.CostoUnitario);
        Assert.Equal(150, detalle.Subtotal);

        var movimiento = ctx.MovimientosInventario.Single(m => m.Tipo == TipoMovimiento.Compra);
        Assert.Equal(5, movimiento.Cantidad);
        Assert.Equal(15, movimiento.StockResultante);
        Assert.Equal(resultado.CompraId, movimiento.CompraId);

        var compra = ctx.Compras.Single();
        Assert.Equal("Distribuidora Caribe", compra.NombreSuplidor);
        Assert.Null(compra.SuplidorId);
    }

    [Fact]
    public async Task Usa_el_nombre_del_suplidor_seleccionado()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);
        var suplidorId = await CrearSuplidorAsync(ctx, "Colmado Don Pepe");

        var resultado = await new CompraService(ctx).ConfirmarAsync(
            Compra(productoId, 1, 30, nombreSuplidor: null, suplidorId: suplidorId), "usuario-1");

        Assert.True(resultado.Exitoso);

        var compra = ctx.Compras.Single();
        Assert.Equal(suplidorId, compra.SuplidorId);
        Assert.Equal("Colmado Don Pepe", compra.NombreSuplidor);
    }

    [Fact]
    public async Task Exige_suplidor_o_nombre()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);

        var resultado = await new CompraService(ctx).ConfirmarAsync(
            Compra(productoId, 1, 30, nombreSuplidor: "   "), "usuario-1");

        Assert.False(resultado.Exitoso);
        Assert.Empty(ctx.Compras.ToList());
        Assert.Equal(10, ctx.Productos.Single().StockActual);
    }

    [Fact]
    public async Task Rechaza_suplidor_inactivo()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);
        var suplidorId = await CrearSuplidorAsync(ctx, "Colmado Don Pepe");

        await new SuplidorService(ctx).CambiarEstadoAsync(suplidorId, false);

        var resultado = await new CompraService(ctx).ConfirmarAsync(
            Compra(productoId, 1, 30, nombreSuplidor: null, suplidorId: suplidorId), "usuario-1");

        Assert.False(resultado.Exitoso);
        Assert.Contains("inactivo", resultado.Errores[0]);
        Assert.Empty(ctx.Compras.ToList());
    }

    [Fact]
    public async Task No_acepta_suplidor_de_otra_tienda()
    {
        var db = Guid.NewGuid().ToString();
        int suplidorId;

        using (var ctx1 = CrearContexto(db, 1))
        {
            suplidorId = await CrearSuplidorAsync(ctx1, "Colmado Don Pepe");
        }

        using (var ctx2 = CrearContexto(db, 2))
        {
            var productoId = await CrearProductoAsync(ctx2, "Leche", 40, 10);

            var resultado = await new CompraService(ctx2).ConfirmarAsync(
                Compra(productoId, 1, 20, nombreSuplidor: null, suplidorId: suplidorId), "usuario-2");

            Assert.False(resultado.Exitoso);
            Assert.Empty(ctx2.Compras.ToList());
        }
    }

    [Fact]
    public async Task Rechaza_cantidades_y_costos_invalidos()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);
        var servicio = new CompraService(ctx);

        var costoCero = await servicio.ConfirmarAsync(Compra(productoId, 1, 0), "usuario-1");
        var cantidadCero = await servicio.ConfirmarAsync(Compra(productoId, 0, 30), "usuario-1");

        Assert.False(costoCero.Exitoso);
        Assert.False(cantidadCero.Exitoso);
        Assert.Empty(ctx.Compras.ToList());
        Assert.Equal(10, ctx.Productos.Single().StockActual);
    }

    [Fact]
    public async Task No_compra_productos_de_otra_tienda()
    {
        var db = Guid.NewGuid().ToString();
        int productoId;

        using (var ctx1 = CrearContexto(db, 1))
        {
            productoId = await CrearProductoAsync(ctx1, "Arroz", 50, 10);
        }

        using (var ctx2 = CrearContexto(db, 2))
        {
            var resultado = await new CompraService(ctx2).ConfirmarAsync(
                Compra(productoId, 5, 30), "usuario-2");

            Assert.False(resultado.Exitoso);
        }

        using (var lectura = CrearContexto(db, 1))
        {
            Assert.Equal(10, lectura.Productos.Single().StockActual);
            Assert.Empty(lectura.Compras.ToList());
        }
    }

    [Fact]
    public async Task Rechaza_productos_repetidos()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);

        var datos = new ConfirmarCompraDto
        {
            NombreSuplidor = "Distribuidora Caribe",
            Items = new()
        {
            new ItemCompraDto { ProductoId = productoId, Cantidad = 2, CostoUnitario = 30 },
            new ItemCompraDto { ProductoId = productoId, Cantidad = 3, CostoUnitario = 30 }
        }
        };

        var resultado = await new CompraService(ctx).ConfirmarAsync(datos, "usuario-1");

        Assert.False(resultado.Exitoso);
        Assert.Equal(10, ctx.Productos.Single().StockActual);
    }
}