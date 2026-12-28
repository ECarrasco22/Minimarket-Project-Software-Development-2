using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Services;

namespace MiniMarket.UnitTests;

public class FacturacionServiceTests
{
    private static readonly DateOnly EnUnAno = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1);

    // Un contexto y su servicio, con la tienda ya creada y con RNC
    private static async Task<(AppDbContext ctx, FacturacionService servicio)> PrepararAsync(
        string? baseDatos = null, int tiendaId = 1)
    {
        var tenant = new FakeTenant { TiendaId = tiendaId };
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(baseDatos ?? Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        var ctx = new AppDbContext(options, tenant);
        ctx.Tiendas.Add(new Tienda { Id = tiendaId, Nombre = "Colmado", Rnc = "000000000", Direccion = "Calle 1" });
        await ctx.SaveChangesAsync();

        return (ctx, new FacturacionService(ctx, tenant));
    }

    private static async Task<int> CrearProductoAsync(AppDbContext ctx, string nombre, decimal precio, TasaItbis tasa)
        => (await new ProductoService(ctx).CrearAsync(new ProductoGuardarDto
        {
            Nombre = nombre,
            PrecioVenta = precio,
            CostoCompra = 1,
            StockInicial = 50,
            TasaItbis = tasa
        }, "admin-1")).Id!.Value;

    // Vende con tarjeta, para no depender de la caja
    private static Task<ResultadoVenta> VenderAsync(
        AppDbContext ctx, int productoId, TipoComprobante tipo = TipoComprobante.Consumo,
        string? rnc = null, string? nombre = null)
        => new VentaService(ctx).ConfirmarAsync(new ConfirmarVentaDto
        {
            Items = new() { new ItemVentaDto { ProductoId = productoId, Cantidad = 1 } },
            FormaPago = FormaPago.Tarjeta,
            Comprobante = tipo,
            RncCliente = rnc,
            NombreFiscal = nombre
        }, "caja-1");

    private static RegistrarSecuenciaDto Rango(TipoComprobante tipo, int desde, int hasta) => new()
    {
        Tipo = tipo,
        Desde = desde,
        Hasta = hasta,
        Vence = tipo == TipoComprobante.CreditoFiscal ? EnUnAno : null
    };

    [Theory]
    [InlineData(118, 18, 18)]
    [InlineData(116, 16, 16)]
    [InlineData(100, 18, 15.25)]
    [InlineData(100, 0, 0)]
    public void El_itbis_se_separa_del_precio(double monto, int porcentaje, double esperado)
    {
        Assert.Equal((decimal)esperado, ((decimal)monto).ItbisIncluido(porcentaje));
    }

    [Fact]
    public async Task La_venta_guarda_el_itbis_de_ese_dia()
    {
        var (ctx, _) = await PrepararAsync();
        var productos = new ProductoService(ctx);
        var jabon = await CrearProductoAsync(ctx, "Jabón", 118, TasaItbis.General);

        var venta = await VenderAsync(ctx, jabon);
        await productos.ActualizarAsync(jabon, new ProductoGuardarDto
        {
            Nombre = "Jabón",
            PrecioVenta = 118,
            CostoCompra = 1,
            TasaItbis = TasaItbis.Exento
        });

        var detalle = ctx.DetallesVenta.Single();
        Assert.Equal(118, venta.Total);   // el ITBIS no se suma al total
        Assert.Equal(18, detalle.PorcentajeItbis);
        Assert.Equal(18, detalle.Itbis);
    }

    [Fact]
    public async Task Sin_secuencia_se_vende_sin_comprobante()
    {
        var (ctx, _) = await PrepararAsync();
        var pan = await CrearProductoAsync(ctx, "Pan", 10, TasaItbis.Exento);

        var consumo = await VenderAsync(ctx, pan);
        var credito = await VenderAsync(ctx, pan, TipoComprobante.CreditoFiscal, "000000001", "Empresa");

        Assert.True(consumo.Exitoso);
        Assert.Null(consumo.Ncf);
        Assert.False(credito.Exitoso);
    }

    [Fact]
    public async Task Los_comprobantes_son_consecutivos_por_tipo_y_por_tienda()
    {
        var db = Guid.NewGuid().ToString();
        var (ctx1, servicio1) = await PrepararAsync(db, 1);
        var (ctx2, servicio2) = await PrepararAsync(db, 2);
        var pan1 = await CrearProductoAsync(ctx1, "Pan", 10, TasaItbis.Exento);
        var pan2 = await CrearProductoAsync(ctx2, "Pan", 10, TasaItbis.Exento);

        await servicio1.RegistrarSecuenciaAsync(Rango(TipoComprobante.Consumo, 1, 100));
        await servicio1.RegistrarSecuenciaAsync(Rango(TipoComprobante.CreditoFiscal, 51, 60));
        await servicio2.RegistrarSecuenciaAsync(Rango(TipoComprobante.Consumo, 1, 100));

        Assert.Equal("B0200000001", (await VenderAsync(ctx1, pan1)).Ncf);
        Assert.Equal("B0200000002", (await VenderAsync(ctx1, pan1)).Ncf);
        Assert.Equal("B0100000051",
            (await VenderAsync(ctx1, pan1, TipoComprobante.CreditoFiscal, "000000001", "Empresa")).Ncf);
        Assert.Equal("B0200000001", (await VenderAsync(ctx2, pan2)).Ncf);
    }

    [Fact]
    public async Task El_credito_fiscal_guarda_los_datos_del_cliente()
    {
        var (ctx, servicio) = await PrepararAsync();
        var pan = await CrearProductoAsync(ctx, "Pan", 10, TasaItbis.Exento);
        await servicio.RegistrarSecuenciaAsync(Rango(TipoComprobante.CreditoFiscal, 1, 10));

        var resultado = await VenderAsync(ctx, pan, TipoComprobante.CreditoFiscal, "000-00000-1", " Empresa ");

        Assert.True(resultado.Exitoso);
        var venta = ctx.Ventas.Single();
        Assert.Equal("000000001", venta.RncCliente);
        Assert.Equal("Empresa", venta.NombreFiscal);
        Assert.Equal(EnUnAno, venta.VenceNcf);
    }

    [Theory]
    [InlineData(null, "Empresa")]
    [InlineData("12345", "Empresa")]
    [InlineData("00000000A", "Empresa")]
    [InlineData("000000001", "  ")]
    public async Task Un_credito_fiscal_mal_escrito_no_gasta_numero_ni_stock(string? rnc, string nombre)
    {
        var (ctx, servicio) = await PrepararAsync();
        var pan = await CrearProductoAsync(ctx, "Pan", 10, TasaItbis.Exento);
        await servicio.RegistrarSecuenciaAsync(Rango(TipoComprobante.CreditoFiscal, 1, 10));

        var resultado = await VenderAsync(ctx, pan, TipoComprobante.CreditoFiscal, rnc, nombre);

        Assert.False(resultado.Exitoso);
        Assert.Equal(1, ctx.SecuenciasComprobantes.Single().Siguiente);
        Assert.Equal(50, ctx.Productos.Single().StockActual);
    }

    [Fact]
    public async Task Al_acabarse_la_secuencia_hay_que_registrar_otra()
    {
        var (ctx, servicio) = await PrepararAsync();
        var pan = await CrearProductoAsync(ctx, "Pan", 10, TasaItbis.Exento);
        await servicio.RegistrarSecuenciaAsync(Rango(TipoComprobante.Consumo, 1, 1));
        await VenderAsync(ctx, pan);

        Assert.False((await VenderAsync(ctx, pan)).Exitoso);

        // No se puede volver a usar un número que ya salió
        Assert.False((await servicio.RegistrarSecuenciaAsync(Rango(TipoComprobante.Consumo, 1, 50))).Exitoso);
        Assert.True((await servicio.RegistrarSecuenciaAsync(Rango(TipoComprobante.Consumo, 2, 50))).Exitoso);
        Assert.Equal("B0200000002", (await VenderAsync(ctx, pan)).Ncf);
    }

    [Fact]
    public async Task Una_secuencia_vencida_no_se_usa()
    {
        var (ctx, servicio) = await PrepararAsync();
        var pan = await CrearProductoAsync(ctx, "Pan", 10, TasaItbis.Exento);
        await servicio.RegistrarSecuenciaAsync(Rango(TipoComprobante.CreditoFiscal, 1, 10));
        ctx.SecuenciasComprobantes.Single().Vence = EnUnAno.AddYears(-2);
        await ctx.SaveChangesAsync();

        var resultado = await VenderAsync(ctx, pan, TipoComprobante.CreditoFiscal, "000000001", "Empresa");

        Assert.False(resultado.Exitoso);
        Assert.Contains("venció", resultado.Errores[0]);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 9)]
    [InlineData(1, 100000000)]
    public async Task Rechaza_rangos_imposibles(int desde, int hasta)
    {
        var (_, servicio) = await PrepararAsync();

        Assert.False((await servicio.RegistrarSecuenciaAsync(Rango(TipoComprobante.Consumo, desde, hasta))).Exitoso);
    }

    [Fact]
    public async Task Los_datos_se_guardan_solo_en_la_tienda_actual()
    {
        var db = Guid.NewGuid().ToString();
        var (_, servicio1) = await PrepararAsync(db, 1);
        var (_, servicio2) = await PrepararAsync(db, 2);

        Assert.False((await servicio1.GuardarDatosAsync("123", "Calle 2", null)).Exitoso);
        Assert.True((await servicio1.GuardarDatosAsync("0-00-00000-2", "Calle 2", " ")).Exitoso);

        Assert.Equal("000000002", (await servicio1.ObtenerDatosAsync()).Rnc);
        Assert.Equal("000000000", (await servicio2.ObtenerDatosAsync()).Rnc);
    }

    [Fact]
    public async Task El_resumen_separa_el_itbis_y_no_suma_las_anuladas()
    {
        var (ctx, servicio) = await PrepararAsync();
        await servicio.RegistrarSecuenciaAsync(Rango(TipoComprobante.Consumo, 1, 100));
        var jabon = await CrearProductoAsync(ctx, "Jabón", 118, TasaItbis.General);
        var cafe = await CrearProductoAsync(ctx, "Café", 116, TasaItbis.Reducida);
        var arroz = await CrearProductoAsync(ctx, "Arroz", 50, TasaItbis.Exento);

        await VenderAsync(ctx, jabon);
        await VenderAsync(ctx, cafe);
        await VenderAsync(ctx, arroz);
        var anulada = await VenderAsync(ctx, jabon);
        await new VentaService(ctx).AnularAsync(anulada.VentaId, "Error", "admin-1");

        // Una venta de ayer no entra
        var ayer = await VenderAsync(ctx, jabon);
        ctx.Ventas.Single(v => v.Id == ayer.VentaId).Fecha = DateTime.UtcNow.AddDays(-2);
        await ctx.SaveChangesAsync();

        var resumen = await servicio.ResumenDelDiaAsync(DateTime.UtcNow.AddHours(-1));

        Assert.Equal(3, resumen.Ventas);
        Assert.Equal(284, resumen.Total);
        Assert.Equal(1, resumen.Anuladas);
        Assert.Equal(new int?[] { 18, 16, 0 }, resumen.Itbis.Select(i => i.Porcentaje));
        Assert.Equal(new decimal[] { 100, 100, 50 }, resumen.Itbis.Select(i => i.Base));
        Assert.Equal(34, resumen.Itbis.Sum(i => i.Itbis));

        var consumo = resumen.Comprobantes.Single();
        Assert.Equal(4, consumo.Emitidos);
        Assert.Equal("B0200000004", consumo.Ultimo);
        Assert.Equal("B0200000004", consumo.Anulados.Single());
    }
}