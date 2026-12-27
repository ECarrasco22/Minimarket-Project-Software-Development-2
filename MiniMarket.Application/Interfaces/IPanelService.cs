using MiniMarket.Application.Models;

namespace MiniMarket.Application.Interfaces;

public interface IPanelService
{
    // usuarioId = null: toda la tienda (Admin). Con valor: solo las ventas de ese usuario (Caja)
    Task<PanelDto> ObtenerAsync(string? usuarioId, DateTime inicioDelDiaUtc);
}