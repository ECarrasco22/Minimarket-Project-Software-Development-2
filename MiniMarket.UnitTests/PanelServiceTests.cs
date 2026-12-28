using Microsoft.EntityFrameworkCore;
using MiniMarket.Domain.Entities;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Services;

namespace MiniMarket.UnitTests;

public class PanelServiceTests
{
    // Un "hoy" fijo: así la prueba da lo mismo a cualquier hora
    private static readonly DateTime InicioDelDia = new(2026, 1, 15, 4, 0, 0, DateTimeKind.Utc);

    private AppDbContext CrearContexto(string baseDatos, int? tiendaId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(baseDatos)
            .Options;

        return new AppDbContext(options, new FakeTenant { TiendaId = tiendaId });
    }

    private static async Task SembrarAsync(AppDbContext ctx)
    {
        ctx.Ventas.AddRange(
            new Venta { Numero = 1, Total = 999, UsuarioId = "caja-1", Fecha = InicioDelDia.AddSeconds(-1) }, // ayer
            new Venta { Numero = 2, Total = 100, UsuarioId = "caja-1", Fecha = InicioDelDia },
            new Venta { Numero = 3, Total = 250, UsuarioId = "caja-2", Fecha = InicioDelDia.AddHours(5) });

        ctx.Compras.AddRange(
            new Compra { Numero = 1, Total = 888, UsuarioId = "admin", Fecha = InicioDelDia.AddSeconds(-1) }, // ayer
            new Compra { Numero = 2, Total = 70, UsuarioId = "admin", Fecha = InicioDelDia.AddHours(1) });

        ctx.Productos.AddRange(
            new Producto { Nombre = "Arroz", StockActual = 6, StockMinimo = 5 },
            new Producto { Nombre = "Leche", StockActual = 5, StockMinimo = 5 },
            new Producto { Nombre = "Queso", StockActual = 0, StockMinimo = 5, Activo = false });

        await ctx.SaveChangesAsync();
    }

    [Fact]
    public async Task Admin_ve_los_totales_de_hoy_de_toda_la_tienda()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        await SembrarAsync(ctx);

        var panel = await new PanelService(ctx).ObtenerAsync(null, InicioDelDia);

        Assert.Equal(2, panel.VentasHoy);
        Assert.Equal(350, panel.TotalVentasHoy);
        Assert.Equal(70, panel.TotalComprasHoy);
        Assert.Equal(2, panel.ProductosActivos);
        Assert.Equal(1, panel.ProductosStockBajo);
    }

    [Fact]
    public async Task Caja_solo_ve_sus_ventas_y_no_recibe_las_compras()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        await SembrarAsync(ctx);

        var panel = await new PanelService(ctx).ObtenerAsync("caja-1", InicioDelDia);

        Assert.Equal(1, panel.VentasHoy);
        Assert.Equal(100, panel.TotalVentasHoy);
        Assert.Null(panel.TotalComprasHoy);
    }

    [Fact]
    public async Task El_panel_no_mezcla_tiendas()
    {
        var db = Guid.NewGuid().ToString();

        using (var ctx1 = CrearContexto(db, 1))
        {
            await SembrarAsync(ctx1);
        }

        using var ctx2 = CrearContexto(db, 2);
        var panel = await new PanelService(ctx2).ObtenerAsync(null, InicioDelDia);

        Assert.Equal(0, panel.VentasHoy);
        Assert.Equal(0, panel.TotalVentasHoy);
        Assert.Equal(0, panel.TotalComprasHoy);
        Assert.Equal(0, panel.ProductosActivos);
    }

    [Fact]
    public async Task Las_ventas_anuladas_no_suman_en_el_panel()
    {
        using var ctx = CrearContexto(Guid.NewGuid().ToString(), 1);
        await SembrarAsync(ctx);

        // Se anula la venta de 250
        ctx.Ventas.Single(v => v.Numero == 3).FechaAnulacion = InicioDelDia.AddHours(6);
        await ctx.SaveChangesAsync();

        var panel = await new PanelService(ctx).ObtenerAsync(null, InicioDelDia);

        Assert.Equal(1, panel.VentasHoy);
        Assert.Equal(100, panel.TotalVentasHoy);
    }
}