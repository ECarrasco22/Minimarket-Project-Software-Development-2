using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Services;

namespace MiniMarket.UnitTests;

public class CajaServiceTests
{
    private static AppDbContext CrearContexto(string baseDatos, int? tiendaId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(baseDatos)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        return new AppDbContext(options, new FakeTenant { TiendaId = tiendaId });
    }

    // Vende productos de RD$ 100 cada uno. En efectivo siempre paga con un poco más
    private static async Task<ResultadoVenta> VenderAsync(
        AppDbContext ctx, int cantidad, FormaPago forma, int? clienteId = null)
    {
        if (!ctx.Productos.Any())
        {
            await new ProductoService(ctx).CrearAsync(new ProductoGuardarDto
            {
                Nombre = "Arroz",
                PrecioVenta = 100,
                CostoCompra = 60,
                StockInicial = 50
            }, "admin-1");
        }

        return await new VentaService(ctx).ConfirmarAsync(new ConfirmarVentaDto
        {
            Items = new() { new ItemVentaDto { ProductoId = ctx.Productos.First().Id, Cantidad = cantidad } },
            FormaPago = forma,
            MontoRecibido = forma == FormaPago.Efectivo ? cantidad * 100 + 50 : null,
            ClienteId = clienteId
        }, "caja-1");
    }

    [Fact]
    public async Task El_cierre_suma_solo_el_efectivo_y_calcula_la_diferencia()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var servicio = new CajaService(ctx);
        var clientes = new ClienteService(ctx);
        var clienteId = (await clientes.CrearAsync(new ClienteGuardarDto { Nombre = "María" })).Id!.Value;

        await servicio.AbrirAsync(500, "caja-1");
        await VenderAsync(ctx, 3, FormaPago.Efectivo);                                   // +300, no 350
        await VenderAsync(ctx, 2, FormaPago.Tarjeta);                                    // no toca la caja
        await VenderAsync(ctx, 4, FormaPago.Fiado, clienteId);                           // no toca la caja
        await clientes.AbonarAsync(clienteId, 150, FormaPago.Efectivo, "caja-1");        // +150
        await clientes.AbonarAsync(clienteId, 50, FormaPago.Transferencia, "caja-1");    // no toca la caja
        await servicio.RegistrarMovimientoAsync(true, 200, "Más cambio", "caja-1");      // +200
        await servicio.RegistrarMovimientoAsync(false, 80, "Pago del hielo", "caja-1");  // -80

        var cierre = await servicio.CerrarAsync(1050, null, "caja-1");
        var caja = await servicio.ObtenerAsync(cierre.Id!.Value);

        // 500 + 300 + 150 + 200 - 80 = 1070. Se contaron 1050
        Assert.Equal(1070, caja!.Esperado);
        Assert.Equal(-20, caja.Diferencia);
        Assert.Equal(4, caja.Movimientos.Count);
    }

    [Fact]
    public async Task Sin_caja_abierta_no_se_cobra_en_efectivo_pero_si_con_tarjeta()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);

        var efectivo = await VenderAsync(ctx, 1, FormaPago.Efectivo);

        Assert.False(efectivo.Exitoso);
        Assert.Contains("caja está cerrada", efectivo.Errores[0]);
        Assert.Equal(50, ctx.Productos.Single().StockActual);

        Assert.True((await VenderAsync(ctx, 1, FormaPago.Tarjeta)).Exitoso);
    }

    [Fact]
    public async Task Solo_hay_una_caja_abierta_por_tienda()
    {
        var db = Guid.NewGuid().ToString();
        using var ctx1 = CrearContexto(db, 1);
        using var ctx2 = CrearContexto(db, 2);

        Assert.True((await new CajaService(ctx1).AbrirAsync(100, "caja-1")).Exitoso);
        Assert.False((await new CajaService(ctx1).AbrirAsync(100, "caja-2")).Exitoso);

        // La otra tienda no ve esa caja y puede abrir la suya
        Assert.Null(await new CajaService(ctx2).ObtenerAbiertaAsync());
        Assert.True((await new CajaService(ctx2).AbrirAsync(100, "caja-3")).Exitoso);
    }

    [Fact]
    public async Task Anular_una_venta_de_otro_turno_saca_el_dinero_de_la_caja_de_ahora()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var servicio = new CajaService(ctx);

        await servicio.AbrirAsync(0, "caja-1");
        var venta = await VenderAsync(ctx, 3, FormaPago.Efectivo);
        var ayer = (await servicio.CerrarAsync(300, null, "caja-1")).Id!.Value;

        // Con la caja cerrada no se puede devolver el efectivo
        var ventas = new VentaService(ctx);
        Assert.False((await ventas.AnularAsync(venta.VentaId, "Error", "admin-1")).Exitoso);
        Assert.Equal(47, ctx.Productos.Single().StockActual);

        await servicio.AbrirAsync(1000, "caja-1");
        Assert.True((await ventas.AnularAsync(venta.VentaId, "Error", "admin-1")).Exitoso);

        Assert.Equal(700, (await servicio.ObtenerAbiertaAsync())!.Esperado);

        // La caja de ayer sigue cuadrada
        Assert.Equal(0, (await servicio.ObtenerAsync(ayer))!.Diferencia);
    }

    [Fact]
    public async Task Anular_un_abono_en_efectivo_lo_saca_de_la_caja()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var servicio = new CajaService(ctx);
        var clientes = new ClienteService(ctx);
        var clienteId = (await clientes.CrearAsync(new ClienteGuardarDto { Nombre = "María" })).Id!.Value;
        await servicio.AbrirAsync(0, "caja-1");
        await VenderAsync(ctx, 2, FormaPago.Fiado, clienteId);
        await clientes.AbonarAsync(clienteId, 120, FormaPago.Efectivo, "caja-1");
        Assert.Equal(120, (await servicio.ObtenerAbiertaAsync())!.Esperado);

        await clientes.AnularAbonoAsync(ctx.Abonos.Single().Id, "Eran 12", "admin-1");

        Assert.Equal(0, (await servicio.ObtenerAbiertaAsync())!.Esperado);
    }

    [Fact]
    public async Task Una_caja_cerrada_no_recibe_movimientos_ni_se_cierra_dos_veces()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var servicio = new CajaService(ctx);
        await servicio.AbrirAsync(100, "caja-1");
        await servicio.CerrarAsync(100, null, "caja-1");

        Assert.False((await servicio.RegistrarMovimientoAsync(false, 10, "Hielo", "caja-1")).Exitoso);
        Assert.False((await servicio.CerrarAsync(90, null, "caja-1")).Exitoso);
        Assert.Equal(100, ctx.Cajas.Single().MontoContado);
    }

    [Theory]
    [InlineData(0, "Hielo")]
    [InlineData(-5, "Hielo")]
    [InlineData(10.555, "Hielo")]
    [InlineData(10, "  ")]
    public async Task Rechaza_movimientos_mal_escritos(double monto, string motivo)
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var servicio = new CajaService(ctx);
        await servicio.AbrirAsync(100, "caja-1");

        var resultado = await servicio.RegistrarMovimientoAsync(true, (decimal)monto, motivo, "caja-1");

        Assert.False(resultado.Exitoso);
        Assert.Empty(ctx.MovimientosCaja.ToList());
    }
}