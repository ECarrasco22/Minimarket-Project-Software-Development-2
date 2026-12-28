using Microsoft.EntityFrameworkCore;
using MiniMarket.Domain.Entities;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

// Lo que ventas y abonos necesitan de la caja.
// Se usa siempre dentro de una transacción Serializable: así nadie puede
// cerrar la caja entre que se busca y se guarda el movimiento
internal static class CajaExtensions
{
    public static Task<Caja?> BuscarCajaAbiertaAsync(this AppDbContext db)
        => db.Cajas.FirstOrDefaultAsync(c => c.FechaCierre == null);

    // No guarda: lo hace el SaveChanges de quien la llama
    public static void MoverEfectivo(
        this AppDbContext db, Caja caja, TipoMovimientoCaja tipo, decimal monto, string concepto, string usuarioId)
    {
        db.MovimientosCaja.Add(new MovimientoCaja
        {
            Caja = caja,
            Tipo = tipo,
            Monto = monto,
            Concepto = concepto,
            UsuarioId = usuarioId,
            Fecha = DateTime.UtcNow
        });
    }
}