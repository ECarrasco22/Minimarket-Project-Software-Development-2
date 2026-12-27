using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

public class PanelService : IPanelService
{
    private readonly AppDbContext _db;

    public PanelService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PanelDto> ObtenerAsync(string? usuarioId, DateTime inicioDelDiaUtc)
    {
        var ventas = _db.Ventas.Where(v => v.Fecha >= inicioDelDiaUtc);

        if (usuarioId != null)
        {
            ventas = ventas.Where(v => v.UsuarioId == usuarioId);
        }

        var productos = _db.Productos.Where(p => p.Activo);

        var panel = new PanelDto
        {
            VentasHoy = await ventas.CountAsync(),
            TotalVentasHoy = await ventas.SumAsync(v => v.Total),
            ProductosActivos = await productos.CountAsync(),
            ProductosStockBajo = await productos.CountAsync(p => p.StockActual <= p.StockMinimo)
        };

        // Las compras son información del Admin: al Caja ni se le consultan
        if (usuarioId == null)
        {
            panel.TotalComprasHoy = await _db.Compras
                .Where(c => c.Fecha >= inicioDelDiaUtc)
                .SumAsync(c => c.Total);
        }

        return panel;
    }
}