using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Services;

namespace MiniMarket.UnitTests;

public class ClienteServiceTests
{
    private static AppDbContext CrearContexto(string baseDatos, int? tiendaId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(baseDatos)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        return new AppDbContext(options, new FakeTenant { TiendaId = tiendaId });
    }

    private static async Task<int> CrearClienteAsync(AppDbContext ctx, string nombre, decimal? limite = null)
    {
        // Sin caja abierta no se reciben abonos en efectivo
        await new CajaService(ctx).AbrirAsync(0, "admin-1");

        var resultado = await new ClienteService(ctx).CrearAsync(
            new ClienteGuardarDto { Nombre = nombre, LimiteCredito = limite });

        return resultado.Id!.Value;
    }

    // Vende fiado productos de RD$ 100 cada uno
    private static async Task<ResultadoVenta> FiarAsync(AppDbContext ctx, int? clienteId, int cantidad)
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
            FormaPago = FormaPago.Fiado,
            ClienteId = clienteId
        }, "caja-1");
    }

    private static async Task<decimal> DeudaAsync(AppDbContext ctx, int clienteId)
        => (await new ClienteService(ctx).ObtenerAsync(clienteId))!.Deuda;

    [Fact]
    public async Task Fiar_sube_la_deuda_y_abonar_la_baja()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var clienteId = await CrearClienteAsync(ctx, "María");
        var servicio = new ClienteService(ctx);

        await FiarAsync(ctx, clienteId, 3);
        Assert.Equal(300, await DeudaAsync(ctx, clienteId));

        var abono = await servicio.AbonarAsync(clienteId, 120, FormaPago.Efectivo, "caja-1");

        Assert.True(abono.Exitoso);
        Assert.Equal(180, await DeudaAsync(ctx, clienteId));

        // La libreta arrastra el saldo: 300 y luego 180
        var cuenta = await servicio.ObtenerCuentaAsync(clienteId);
        Assert.Equal(new[] { 300m, 180m }, cuenta!.Movimientos.Select(m => m.Saldo).ToArray());
    }

    [Fact]
    public async Task No_se_fia_sin_cliente()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);

        var resultado = await FiarAsync(ctx, null, 1);

        Assert.False(resultado.Exitoso);
        Assert.Equal(50, ctx.Productos.Single().StockActual);
        Assert.Empty(ctx.Ventas.ToList());
    }

    [Fact]
    public async Task No_se_fia_a_un_cliente_inactivo_pero_si_puede_abonar()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var clienteId = await CrearClienteAsync(ctx, "María");
        var servicio = new ClienteService(ctx);
        await FiarAsync(ctx, clienteId, 1);
        await servicio.CambiarEstadoAsync(clienteId, false);

        var venta = await FiarAsync(ctx, clienteId, 1);
        var abono = await servicio.AbonarAsync(clienteId, 100, FormaPago.Efectivo, "caja-1");

        Assert.False(venta.Exitoso);
        Assert.True(abono.Exitoso);
    }

    [Fact]
    public async Task El_limite_cuenta_lo_que_ya_debe()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var clienteId = await CrearClienteAsync(ctx, "María", limite: 500);

        Assert.True((await FiarAsync(ctx, clienteId, 3)).Exitoso);    // debe 300
        var pasada = await FiarAsync(ctx, clienteId, 3);              // serían 600
        var justa = await FiarAsync(ctx, clienteId, 2);               // 500 exactos

        Assert.False(pasada.Exitoso);
        Assert.Contains("límite", pasada.Errores[0]);
        Assert.True(justa.Exitoso);
    }

    [Fact]
    public async Task No_se_fia_a_un_cliente_de_otra_tienda()
    {
        var db = Guid.NewGuid().ToString();
        int clienteId;

        using (var ctx1 = CrearContexto(db, 1))
        {
            clienteId = await CrearClienteAsync(ctx1, "María");
        }

        using var ctx2 = CrearContexto(db, 2);

        Assert.False((await FiarAsync(ctx2, clienteId, 1)).Exitoso);
        Assert.Null(await new ClienteService(ctx2).ObtenerCuentaAsync(clienteId));
    }

    [Theory]
    [InlineData(0, FormaPago.Efectivo)]
    [InlineData(100.01, FormaPago.Efectivo)]   // un centavo más que la deuda
    [InlineData(50, FormaPago.Fiado)]          // una deuda no se paga fiando
    public async Task Rechaza_abonos_que_no_tienen_sentido(double monto, FormaPago forma)
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var clienteId = await CrearClienteAsync(ctx, "María");
        await FiarAsync(ctx, clienteId, 1);   // debe 100

        var resultado = await new ClienteService(ctx).AbonarAsync(clienteId, (decimal)monto, forma, "caja-1");

        Assert.False(resultado.Exitoso);
        Assert.Equal(100, await DeudaAsync(ctx, clienteId));
    }

    [Fact]
    public async Task Anular_la_venta_baja_la_deuda()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var clienteId = await CrearClienteAsync(ctx, "María");
        await FiarAsync(ctx, clienteId, 1);
        var venta = await FiarAsync(ctx, clienteId, 2);

        await new VentaService(ctx).AnularAsync(venta.VentaId, "Error", "admin-1");

        Assert.Equal(100, await DeudaAsync(ctx, clienteId));
    }

    [Fact]
    public async Task Anular_un_abono_sube_la_deuda_y_queda_en_la_cuenta()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var clienteId = await CrearClienteAsync(ctx, "María");
        var servicio = new ClienteService(ctx);
        await FiarAsync(ctx, clienteId, 3);
        await servicio.AbonarAsync(clienteId, 200, FormaPago.Efectivo, "caja-1");
        var abonoId = ctx.Abonos.Single().Id;

        var sinMotivo = await servicio.AnularAbonoAsync(abonoId, " ", "admin-1");
        var primera = await servicio.AnularAbonoAsync(abonoId, "Eran 20", "admin-1");
        var segunda = await servicio.AnularAbonoAsync(abonoId, "Eran 20", "admin-1");

        Assert.False(sinMotivo.Exitoso);
        Assert.True(primera.Exitoso);
        Assert.False(segunda.Exitoso);
        Assert.Equal(300, await DeudaAsync(ctx, clienteId));

        var cuenta = await servicio.ObtenerCuentaAsync(clienteId);
        Assert.Equal(2, cuenta!.Movimientos.Count);
        Assert.True(cuenta.Movimientos[1].Anulado);
        Assert.Equal(300, cuenta.Movimientos[1].Saldo);
    }

    [Theory]
    [InlineData("001-1234567-8", "00112345678")]   // cédula con guiones
    [InlineData("131234567", "131234567")]         // RNC
    [InlineData("", null)]
    public async Task El_documento_se_guarda_sin_guiones(string escrito, string? guardado)
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);

        var resultado = await new ClienteService(ctx).CrearAsync(
            new ClienteGuardarDto { Nombre = "María", Documento = escrito });

        Assert.True(resultado.Exitoso);
        Assert.Equal(guardado, ctx.Clientes.Single().Documento);
    }

    [Fact]
    public async Task Rechaza_nombres_repetidos_y_documentos_mal_escritos()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        var servicio = new ClienteService(ctx);
        await CrearClienteAsync(ctx, "María");

        var repetido = await servicio.CrearAsync(new ClienteGuardarDto { Nombre = " María " });
        var corto = await servicio.CrearAsync(new ClienteGuardarDto { Nombre = "José", Documento = "12345" });

        Assert.False(repetido.Exitoso);
        Assert.False(corto.Exitoso);
        Assert.Single(ctx.Clientes.ToList());
    }
}