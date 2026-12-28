using MiniMarket.Domain.Enums;

namespace MiniMarket.Domain.Entities;

// Un pago que hace el cliente para bajar su deuda
public class Abono : EntidadDeTienda
{
    public int ClienteId { get; set; }
    public Cliente Cliente { get; set; } = null!;
    public decimal Monto { get; set; }
    public FormaPago FormaPago { get; set; } = FormaPago.Efectivo;
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public string UsuarioId { get; set; } = string.Empty;

    // Igual que en Venta: si FechaAnulacion tiene valor, está anulado
    public DateTime? FechaAnulacion { get; set; }
    public string? UsuarioAnulacionId { get; set; }
    public string? MotivoAnulacion { get; set; }
}