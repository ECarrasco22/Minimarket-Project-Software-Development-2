using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Services;

namespace MiniMarket.UnitTests;

public class VentaServiceTests
{
    private AppDbContext CrearContexto(string baseDatos, int? tiendaId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(baseDatos)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        return new AppDbContext(options, new FakeTenant { TiendaId = tiendaId });
    }

    // Crea un producto con ProductoService y devuelve su Id
    private async Task<int> CrearProductoAsync(AppDbContext ctx, string nombre, decimal precio, int stock)
    {
        // Sin caja abierta no se puede cobrar en efectivo
        await new CajaService(ctx).AbrirAsync(0, "usuario-1");

        await new ProductoService(ctx).CrearAsync(new ProductoGuardarDto
        {
            Nombre = nombre,
            PrecioVenta = precio,
            CostoCompra = precio / 2,
            StockInicial = stock
        }, "usuario-1");

        return ctx.Productos.Single(p => p.Nombre == nombre).Id;
    }

    // Arma una venta de un solo producto. Con tarjeta no hace falta el monto recibido
    private static ConfirmarVentaDto Venta(
        int productoId, int cantidad, FormaPago forma = FormaPago.Tarjeta, decimal? recibido = null)
        => new()
        {
            Items = new() { new ItemVentaDto { ProductoId = productoId, Cantidad = cantidad } },
            FormaPago = forma,
            MontoRecibido = recibido
        };

    // Las pruebas van aquí

    [Fact]
    public async Task Venta_descuenta_stock_y_registra_movimiento()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);
        var servicio = new VentaService(ctx);

        var resultado = await servicio.ConfirmarAsync(Venta(productoId, 3), "usuario-1");

        Assert.True(resultado.Exitoso);
        Assert.Equal(1, resultado.Numero);
        Assert.Equal(150, resultado.Total);

        Assert.Equal(7, ctx.Productos.Single().StockActual);

        var detalle = ctx.DetallesVenta.Single();
        Assert.Equal(3, detalle.Cantidad);
        Assert.Equal(50, detalle.PrecioUnitario);
        Assert.Equal(150, detalle.Subtotal);

        var movimiento = ctx.MovimientosInventario.Single(m => m.Tipo == TipoMovimiento.Venta);
        Assert.Equal(-3, movimiento.Cantidad);
        Assert.Equal(7, movimiento.StockResultante);
        Assert.Equal(resultado.VentaId, movimiento.VentaId);
    }

    [Fact]
    public async Task No_permite_vender_mas_que_el_stock()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 5);
        var servicio = new VentaService(ctx);

        var resultado = await servicio.ConfirmarAsync(Venta(productoId, 6), "usuario-1");

        Assert.False(resultado.Exitoso);
        Assert.Contains("Stock insuficiente", resultado.Errores[0]);
        Assert.Equal(5, ctx.Productos.Single().StockActual);
        Assert.Empty(ctx.Ventas.ToList());
    }

    [Fact]
    public async Task Numero_de_venta_es_consecutivo_por_tienda()
    {
        var db = Guid.NewGuid().ToString();

        using (var ctx1 = CrearContexto(db, 1))
        {
            var productoId = await CrearProductoAsync(ctx1, "Arroz", 50, 10);
            var servicio = new VentaService(ctx1);

            var primera = await servicio.ConfirmarAsync(Venta(productoId, 1), "usuario-1");
            var segunda = await servicio.ConfirmarAsync(Venta(productoId, 1), "usuario-1");

            Assert.Equal(1, primera.Numero);
            Assert.Equal(2, segunda.Numero);
        }

        using (var ctx2 = CrearContexto(db, 2))
        {
            var productoId = await CrearProductoAsync(ctx2, "Leche", 40, 10);

            var venta = await new VentaService(ctx2).ConfirmarAsync(Venta(productoId, 1), "usuario-2");

            Assert.Equal(1, venta.Numero);
        }
    }

    [Fact]
    public async Task No_vende_productos_de_otra_tienda()
    {
        var db = Guid.NewGuid().ToString();
        int productoId;

        using (var ctx1 = CrearContexto(db, 1))
        {
            productoId = await CrearProductoAsync(ctx1, "Arroz", 50, 10);
        }

        using (var ctx2 = CrearContexto(db, 2))
        {
            var resultado = await new VentaService(ctx2).ConfirmarAsync(Venta(productoId, 1), "usuario-2");

            Assert.False(resultado.Exitoso);
        }

        using (var lectura = CrearContexto(db, 1))
        {
            Assert.Equal(10, lectura.Productos.Single().StockActual);
            Assert.Empty(lectura.Ventas.ToList());
        }
    }

    [Fact]
    public async Task El_precio_de_la_venta_no_cambia_si_cambia_el_producto()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);

        await new VentaService(ctx).ConfirmarAsync(Venta(productoId, 2), "usuario-1");

        await new ProductoService(ctx).ActualizarAsync(productoId, new ProductoGuardarDto
        {
            Nombre = "Arroz",
            PrecioVenta = 80,
            CostoCompra = 30
        });

        Assert.Equal(80, ctx.Productos.Single().PrecioVenta);
        Assert.Equal(50, ctx.DetallesVenta.Single().PrecioUnitario);
    }

    [Fact]
    public async Task Caja_solo_ve_sus_ventas()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);
        var servicio = new VentaService(ctx);

        await servicio.ConfirmarAsync(Venta(productoId, 1), "usuario-1");
        await servicio.ConfirmarAsync(Venta(productoId, 1), "usuario-2");

        var propias = await servicio.ListarAsync("usuario-1");
        var todas = await servicio.ListarAsync(null);

        Assert.Single(propias);
        Assert.Equal(2, todas.Count);

        var ventaAjena = ctx.Ventas.Single(v => v.UsuarioId == "usuario-2");

        Assert.Null(await servicio.ObtenerAsync(ventaAjena.Id, "usuario-1"));
        Assert.NotNull(await servicio.ObtenerAsync(ventaAjena.Id, null));
    }

    [Fact]
    public async Task Rechaza_productos_inactivos()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);

        // 1. Desactivar el producto
        await new ProductoService(ctx).CambiarEstadoAsync(productoId, false);

        // 2. Intentar venderlo
        var resultado = await new VentaService(ctx).ConfirmarAsync(Venta(productoId, 1), "usuario-1");

        // 3. Debe fallar y no tocar nada
        Assert.False(resultado.Exitoso);
        Assert.Contains("inactivo", resultado.Errores[0]);
        Assert.Equal(10, ctx.Productos.Single().StockActual);
        Assert.Empty(ctx.Ventas.ToList());
    }

    [Fact]
    public async Task Une_lineas_repetidas()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);

        // El mismo producto llega en dos líneas: 2 + 3
        var items = new List<ItemVentaDto>
    {
        new ItemVentaDto { ProductoId = productoId, Cantidad = 2 },
        new ItemVentaDto { ProductoId = productoId, Cantidad = 3 }
    };

        var resultado = await new VentaService(ctx).ConfirmarAsync(
            new ConfirmarVentaDto { Items = items, FormaPago = FormaPago.Tarjeta }, "usuario-1");

        Assert.True(resultado.Exitoso);
        Assert.Equal(250, resultado.Total);

        // Se vendieron 5 en total
        Assert.Equal(5, ctx.Productos.Single().StockActual);

        // Una sola línea de detalle, con la suma
        var detalle = ctx.DetallesVenta.Single();
        Assert.Equal(5, detalle.Cantidad);
        Assert.Equal(250, detalle.Subtotal);

        // Y un solo movimiento de inventario
        var movimiento = ctx.MovimientosInventario.Single(m => m.Tipo == TipoMovimiento.Venta);
        Assert.Equal(-5, movimiento.Cantidad);
        Assert.Equal(5, movimiento.StockResultante);
    }

    [Fact]
    public async Task No_permite_lineas_repetidas_que_superen_el_stock()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 4);

        // Cada línea por separado cabe (3 <= 4), pero juntas suman 6
        var items = new List<ItemVentaDto>
    {
        new ItemVentaDto { ProductoId = productoId, Cantidad = 3 },
        new ItemVentaDto { ProductoId = productoId, Cantidad = 3 }
    };

        var resultado = await new VentaService(ctx).ConfirmarAsync(
            new ConfirmarVentaDto { Items = items, FormaPago = FormaPago.Tarjeta }, "usuario-1");

        Assert.False(resultado.Exitoso);
        Assert.Contains("Stock insuficiente", resultado.Errores[0]);
        Assert.Equal(4, ctx.Productos.Single().StockActual);
        Assert.Empty(ctx.Ventas.ToList());
    }

    [Fact]
    public async Task El_limite_trae_las_ventas_mas_recientes()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);
        var servicio = new VentaService(ctx);

        await servicio.ConfirmarAsync(Venta(productoId, 1), "usuario-1");
        await servicio.ConfirmarAsync(Venta(productoId, 1), "usuario-1");
        await servicio.ConfirmarAsync(Venta(productoId, 1), "usuario-1");

        var ventas = await servicio.ListarAsync(null, limite: 2);

        // De las ventas 1, 2 y 3 deben venir la 3 y la 2, nunca la 1
        Assert.Equal(new[] { 3, 2 }, ventas.Select(v => v.Numero).ToArray());
    }

    [Fact]
    public async Task Venta_en_efectivo_guarda_lo_recibido_y_calcula_la_devuelta()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);
        var servicio = new VentaService(ctx);

        // 3 x 50 = 150. Paga con 200
        var resultado = await servicio.ConfirmarAsync(
            Venta(productoId, 3, FormaPago.Efectivo, 200), "usuario-1");

        Assert.True(resultado.Exitoso);
        Assert.Equal(50, resultado.Devuelta);

        var detalle = await servicio.ObtenerAsync(resultado.VentaId, null);
        Assert.Equal(FormaPago.Efectivo, detalle!.FormaPago);
        Assert.Equal(200, detalle.MontoRecibido);
        Assert.Equal(50, detalle.Devuelta);
    }

    [Theory]
    [InlineData(null, "Escribe con cuánto paga")]   // no escribió nada
    [InlineData(149.99, "no alcanza")]              // falta un centavo
    [InlineData(150.555, "dos decimales")]
    [InlineData(7460123.0, "demasiado alta")]       // parece un código de barras
    public async Task Efectivo_mal_escrito_no_registra_la_venta(double? recibido, string mensaje)
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);

        var resultado = await new VentaService(ctx).ConfirmarAsync(
            Venta(productoId, 3, FormaPago.Efectivo, (decimal?)recibido), "usuario-1");

        Assert.False(resultado.Exitoso);
        Assert.Contains(mensaje, resultado.Errores[0]);
        Assert.Equal(10, ctx.Productos.Single().StockActual);
        Assert.Empty(ctx.Ventas.ToList());
    }

    [Fact]
    public async Task Pago_exacto_da_devuelta_cero()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);

        var resultado = await new VentaService(ctx).ConfirmarAsync(
            Venta(productoId, 3, FormaPago.Efectivo, 150), "usuario-1");

        Assert.True(resultado.Exitoso);
        Assert.Equal(0, resultado.Devuelta);
    }

    [Theory]
    [InlineData(FormaPago.Tarjeta)]
    [InlineData(FormaPago.Transferencia)]
    public async Task Sin_efectivo_no_hay_monto_recibido_ni_devuelta(FormaPago forma)
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);
        var servicio = new VentaService(ctx);

        // Aunque llegue un monto, se ignora
        var resultado = await servicio.ConfirmarAsync(Venta(productoId, 1, forma, 500), "usuario-1");

        Assert.True(resultado.Exitoso);
        Assert.Null(resultado.Devuelta);

        var venta = ctx.Ventas.Single();
        Assert.Equal(forma, venta.FormaPago);
        Assert.Null(venta.MontoRecibido);
        Assert.Equal(forma, (await servicio.ListarAsync(null)).Single().FormaPago);
    }

    [Fact]
    public async Task Rechaza_una_forma_de_pago_que_no_existe()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);

        var resultado = await new VentaService(ctx).ConfirmarAsync(
            Venta(productoId, 1, (FormaPago)99), "usuario-1");

        Assert.False(resultado.Exitoso);
        Assert.Empty(ctx.Ventas.ToList());
    }

    [Fact]
    public async Task Anular_regresa_el_stock_y_deja_la_venta_en_el_historial()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);
        var servicio = new VentaService(ctx);
        var venta = await servicio.ConfirmarAsync(Venta(productoId, 3), "caja-1");

        var resultado = await servicio.AnularAsync(venta.VentaId, "  Producto equivocado  ", "admin-1");

        Assert.True(resultado.Exitoso);
        Assert.Equal(10, ctx.Productos.Single().StockActual);

        // Sigue en el historial, con su total original
        var fila = (await servicio.ListarAsync(null)).Single();
        Assert.True(fila.Anulada);
        Assert.Equal(150, fila.Total);

        var guardada = ctx.Ventas.Single();
        Assert.NotNull(guardada.FechaAnulacion);
        Assert.Equal("admin-1", guardada.UsuarioAnulacionId);
        Assert.Equal("Producto equivocado", guardada.MotivoAnulacion);

        var movimiento = ctx.MovimientosInventario.Single(m => m.Tipo == TipoMovimiento.Anulacion);
        Assert.Equal(3, movimiento.Cantidad);
        Assert.Equal(10, movimiento.StockResultante);
        Assert.Equal(venta.VentaId, movimiento.VentaId);
    }

    [Fact]
    public async Task No_se_puede_anular_dos_veces()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);
        var servicio = new VentaService(ctx);
        var venta = await servicio.ConfirmarAsync(Venta(productoId, 3), "caja-1");

        await servicio.AnularAsync(venta.VentaId, "Error", "admin-1");
        var segunda = await servicio.AnularAsync(venta.VentaId, "Error", "admin-1");

        Assert.False(segunda.Exitoso);
        Assert.Contains("ya estaba anulada", segunda.Errores[0]);

        // El stock regresó una sola vez: 10, no 13
        Assert.Equal(10, ctx.Productos.Single().StockActual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Anular_exige_un_motivo(string? motivo)
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);
        var servicio = new VentaService(ctx);
        var venta = await servicio.ConfirmarAsync(Venta(productoId, 3), "caja-1");

        var resultado = await servicio.AnularAsync(venta.VentaId, motivo, "admin-1");

        Assert.False(resultado.Exitoso);
        Assert.Equal(7, ctx.Productos.Single().StockActual);
        Assert.Null(ctx.Ventas.Single().FechaAnulacion);
    }

    [Fact]
    public async Task No_anula_ventas_de_otra_tienda()
    {
        var db = Guid.NewGuid().ToString();
        int ventaId;

        using (var ctx1 = CrearContexto(db, 1))
        {
            var productoId = await CrearProductoAsync(ctx1, "Arroz", 50, 10);
            ventaId = (await new VentaService(ctx1).ConfirmarAsync(Venta(productoId, 3), "caja-1")).VentaId;
        }

        using (var ctx2 = CrearContexto(db, 2))
        {
            var resultado = await new VentaService(ctx2).AnularAsync(ventaId, "Error", "admin-2");

            Assert.False(resultado.Exitoso);
        }

        using (var lectura = CrearContexto(db, 1))
        {
            Assert.Equal(7, lectura.Productos.Single().StockActual);
            Assert.Null(lectura.Ventas.Single().FechaAnulacion);
        }
    }

    [Fact]
    public async Task Anular_regresa_el_stock_aunque_el_producto_este_inactivo()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);
        var servicio = new VentaService(ctx);
        var venta = await servicio.ConfirmarAsync(Venta(productoId, 3), "caja-1");
        await new ProductoService(ctx).CambiarEstadoAsync(productoId, false);

        var resultado = await servicio.AnularAsync(venta.VentaId, "Error", "admin-1");

        Assert.True(resultado.Exitoso);
        Assert.Equal(10, ctx.Productos.Single().StockActual);
    }

    [Fact]
    public async Task La_venta_guarda_el_costo_del_momento()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var productoId = await CrearProductoAsync(ctx, "Arroz", 50, 10);   // costo: 25

        await new VentaService(ctx).ConfirmarAsync(Venta(productoId, 2), "usuario-1");

        // El costo sube después de la venta
        await new ProductoService(ctx).ActualizarAsync(productoId, new ProductoGuardarDto
        {
            Nombre = "Arroz",
            PrecioVenta = 50,
            CostoCompra = 40
        });

        Assert.Equal(25, ctx.DetallesVenta.Single().CostoUnitario);
    }
}