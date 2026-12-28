namespace MiniMarket.Domain.Entities;

// Un turno de caja: desde que se abre hasta que se cuenta y se cierra
public class Caja : EntidadDeTienda
{
    public DateTime FechaApertura { get; set; } = DateTime.UtcNow;
    public string UsuarioAperturaId { get; set; } = string.Empty;
    public decimal MontoInicial { get; set; }

    // Los cuatro quedan en null mientras la caja está abierta
    public DateTime? FechaCierre { get; set; }
    public string? UsuarioCierreId { get; set; }
    public decimal? MontoContado { get; set; }
    public string? Nota { get; set; }

    public ICollection<MovimientoCaja> Movimientos { get; set; } = new List<MovimientoCaja>();
}