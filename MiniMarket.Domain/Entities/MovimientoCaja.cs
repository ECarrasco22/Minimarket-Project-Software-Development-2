using MiniMarket.Domain.Enums;

namespace MiniMarket.Domain.Entities;

// Cada vez que entra o sale efectivo. Es a la caja lo que
// MovimientoInventario es al stock
public class MovimientoCaja : EntidadDeTienda
{
    public int CajaId { get; set; }
    public Caja Caja { get; set; } = null!;
    public TipoMovimientoCaja Tipo { get; set; }

    // Positivo entra, negativo sale
    public decimal Monto { get; set; }
    public string Concepto { get; set; } = string.Empty;
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public string UsuarioId { get; set; } = string.Empty;
}