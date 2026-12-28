using Microsoft.EntityFrameworkCore;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

// La regla de cuánto debe un cliente, en un solo lugar.
// La usan VentaService (para el límite) y ClienteService (para los abonos)
internal static class DeudaExtensions
{
    public static async Task<decimal> CalcularDeudaAsync(this AppDbContext db, int clienteId)
    {
        var fiado = await db.Ventas
            .Where(v => v.ClienteId == clienteId
                && v.FormaPago == FormaPago.Fiado
                && v.FechaAnulacion == null)
            .SumAsync(v => v.Total);

        var abonado = await db.Abonos
            .Where(a => a.ClienteId == clienteId && a.FechaAnulacion == null)
            .SumAsync(a => a.Monto);

        return fiado - abonado;
    }
}