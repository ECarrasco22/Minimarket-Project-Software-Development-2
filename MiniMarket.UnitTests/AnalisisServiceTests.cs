using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Services;

namespace MiniMarket.UnitTests;

public class AnalisisServiceTests
{
    // Un día fijo: si las pruebas usaran la fecha de hoy, su resultado dependería de la hora
    private static readonly DateOnly Dia = new(2026, 3, 10);

    private static AppDbContext CrearContexto(string? baseDatos = null, int tiendaId = 1)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(baseDatos ?? Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        return new AppDbContext(options, new FakeTenant { TiendaId = tiendaId });
    }

    // El producto existe desde un mes antes del día de las pruebas
    private static async Task<int> CrearProductoAsync(
        AppDbContext ctx, string nombre, decimal precio, decimal costo, TasaItbis tasa = TasaItbis.Exento)
    {
        var id = (await new ProductoService(ctx).CrearAsync(new ProductoGuardarDto
        {
            Nombre = nombre,
            PrecioVenta = precio,
            CostoCompra = costo,
            StockInicial = 100,
            TasaItbis = tasa
        }, "admin-1")).Id!.Value;

        ctx.MovimientosInventario.Single(m => m.ProductoId == id).Fecha = Hora(Dia.AddMonths(-1), 8);
        await ctx.SaveChangesAsync();

        return id;
    }

    // Una hora de República Dominicana, en UTC
    private static DateTime Hora(DateOnly dia, int hora) => dia.ToDateTime(new TimeOnly(hora, 0)).AddHours(4);

    // Vende con tarjeta, para no depender de la caja, y luego mueve la venta a la fecha pedida
    private static async Task<int> VenderAsync(
        AppDbContext ctx, int productoId, int cantidad, DateOnly? dia = null, int hora = 12)
    {
        var resultado = await new VentaService(ctx).ConfirmarAsync(new ConfirmarVentaDto
        {
            Items = new() { new ItemVentaDto { ProductoId = productoId, Cantidad = cantidad } },
            FormaPago = FormaPago.Tarjeta
        }, "caja-1");

        ctx.Ventas.Single(v => v.Id == resultado.VentaId).Fecha = Hora(dia ?? Dia, hora);
        await ctx.SaveChangesAsync();

        return resultado.VentaId;
    }

    private static Task<AnalisisDto> AnalizarAsync(
        AppDbContext ctx, OrdenProductos orden = OrdenProductos.Unidades, int dias = 1)
        => new AnalisisService(ctx).ObtenerAsync(Dia.AddDays(1 - dias), Dia, orden);

    [Fact]
    public async Task Cuenta_solo_las_ventas_validas_del_periodo_y_de_la_tienda()
    {
        var db = Guid.NewGuid().ToString();
        using var ctx = CrearContexto(db);
        using var otra = CrearContexto(db, 2);
        var arroz = await CrearProductoAsync(ctx, "Arroz", 100, 60);

        await VenderAsync(ctx, arroz, 2);
        await VenderAsync(ctx, arroz, 5, Dia.AddDays(-1));
        await VenderAsync(ctx, arroz, 7, Dia.AddDays(1));
        var anulada = await VenderAsync(ctx, arroz, 3);
        await new VentaService(ctx).AnularAsync(anulada, "Error", "admin-1");
        await VenderAsync(otra, await CrearProductoAsync(otra, "Pan", 10, 5), 1);

        var analisis = await AnalizarAsync(ctx);

        Assert.Equal(1, analisis.Ventas);
        Assert.Equal(200, analisis.Total);
        Assert.Equal(500, analisis.TotalAnterior);
        Assert.Equal(2, analisis.Productos.Single().Unidades);
    }

    [Fact]
    public async Task La_ganancia_quita_el_itbis_y_el_costo_de_ese_dia()
    {
        using var ctx = CrearContexto();
        var jabon = await CrearProductoAsync(ctx, "Jabón", 118, 70, TasaItbis.General);
        await VenderAsync(ctx, jabon, 2);

        // Subir el costo después no cambia lo que ya se ganó
        ctx.Productos.Single().CostoCompra = 90;
        await ctx.SaveChangesAsync();

        // 236 vendidos - 36 de ITBIS - 140 de costo
        Assert.Equal(60, (await AnalizarAsync(ctx)).Ganancia);
    }

    [Fact]
    public async Task Una_venta_sin_costo_guardado_no_se_cuenta_como_ganancia()
    {
        using var ctx = CrearContexto();
        var arroz = await CrearProductoAsync(ctx, "Arroz", 100, 60);
        var pan = await CrearProductoAsync(ctx, "Pan", 10, 6);
        await VenderAsync(ctx, arroz, 1);
        await VenderAsync(ctx, pan, 1);
        ctx.DetallesVenta.Single(d => d.ProductoId == arroz).CostoUnitario = null;
        await ctx.SaveChangesAsync();

        var analisis = await AnalizarAsync(ctx);

        Assert.Equal(4, analisis.Ganancia);
        Assert.Equal(100, analisis.VendidoSinDatos);
        Assert.Null(analisis.Productos.Single(p => p.Nombre == "Arroz").Ganancia);
    }

    [Theory]
    [InlineData(OrdenProductos.Unidades, "Pan")]
    [InlineData(OrdenProductos.Vendido, "Whisky")]
    [InlineData(OrdenProductos.Ganancia, "Queso")]
    public async Task El_primero_depende_de_como_se_ordene(OrdenProductos orden, string primero)
    {
        using var ctx = CrearContexto();
        await VenderAsync(ctx, await CrearProductoAsync(ctx, "Pan", 10, 9), 20);          // 200, gana 20
        await VenderAsync(ctx, await CrearProductoAsync(ctx, "Whisky", 1000, 950), 1);    // 1000, gana 50
        await VenderAsync(ctx, await CrearProductoAsync(ctx, "Queso", 300, 100), 2);      // 600, gana 400

        Assert.Equal(primero, (await AnalizarAsync(ctx, orden)).Productos[0].Nombre);
    }

    [Fact]
    public async Task Los_graficos_usan_la_hora_dominicana()
    {
        using var ctx = CrearContexto();
        var pan = await CrearProductoAsync(ctx, "Pan", 10, 5);

        // Las 11 de la noche de aquí ya son las 3 de la mañana del día siguiente en UTC
        await VenderAsync(ctx, pan, 1, hora: 23);
        await VenderAsync(ctx, pan, 2, hora: 21);

        var analisis = await AnalizarAsync(ctx, dias: 3);

        // Los días sin ventas también salen, en cero
        Assert.Equal(new[] { "08/03", "09/03", "10/03" }, analisis.PorFecha.Select(p => p.Etiqueta));
        Assert.Equal(new decimal[] { 0, 0, 30 }, analisis.PorFecha.Select(p => p.Total));

        Assert.Equal(new[] { "9 PM", "10 PM", "11 PM" }, analisis.PorHora.Select(p => p.Etiqueta));
        Assert.Equal(new decimal[] { 20, 0, 10 }, analisis.PorHora.Select(p => p.Total));
    }

    [Fact]
    public async Task Un_periodo_largo_se_agrupa_por_mes()
    {
        using var ctx = CrearContexto();
        var pan = await CrearProductoAsync(ctx, "Pan", 10, 5);
        await VenderAsync(ctx, pan, 1);
        await VenderAsync(ctx, pan, 2, Dia.AddDays(-5));
        await VenderAsync(ctx, pan, 4, Dia.AddMonths(-1));

        // Del 10 de enero al 10 de marzo
        var analisis = await AnalizarAsync(ctx, dias: 60);

        Assert.Equal(new decimal[] { 0, 40, 30 }, analisis.PorFecha.Select(p => p.Total));
    }

    [Fact]
    public async Task Sin_movimiento_son_los_que_tienen_stock_y_no_se_vendieron()
    {
        using var ctx = CrearContexto();
        var vendido = await CrearProductoAsync(ctx, "Vendido", 10, 5);
        var parado = await CrearProductoAsync(ctx, "Parado", 10, 5);
        var soloAnulado = await CrearProductoAsync(ctx, "Solo anulado", 10, 2);
        var agotado = await CrearProductoAsync(ctx, "Agotado", 10, 5);
        var inactivo = await CrearProductoAsync(ctx, "Inactivo", 10, 5);
        var nuevo = await CrearProductoAsync(ctx, "Nuevo", 10, 5);

        await VenderAsync(ctx, vendido, 1);
        await VenderAsync(ctx, parado, 10, Dia.AddDays(-20));
        var venta = await VenderAsync(ctx, soloAnulado, 1);
        await new VentaService(ctx).AnularAsync(venta, "Error", "admin-1");
        ctx.Productos.Single(p => p.Id == agotado).StockActual = 0;
        ctx.Productos.Single(p => p.Id == inactivo).Activo = false;
        ctx.MovimientosInventario.Single(m => m.ProductoId == nuevo).Fecha = Hora(Dia, 9);
        await ctx.SaveChangesAsync();

        var analisis = await AnalizarAsync(ctx);

        // Primero el que tiene más dinero en el estante: 90 x 5 y 100 x 2
        Assert.Equal(new[] { "Parado", "Solo anulado" }, analisis.SinMovimiento.Select(p => p.Nombre));
        Assert.Equal(650, analisis.DineroParado);
        Assert.Equal(Hora(Dia.AddDays(-20), 12), analisis.SinMovimiento[0].UltimaVenta);
        Assert.Null(analisis.SinMovimiento[1].UltimaVenta);
    }

    [Fact]
    public async Task Sin_ventas_no_falla()
    {
        using var ctx = CrearContexto();

        var analisis = await AnalizarAsync(ctx);

        Assert.Equal(0, analisis.Total);
        Assert.Null(analisis.Ganancia);
        Assert.Empty(analisis.PorHora);
    }
}