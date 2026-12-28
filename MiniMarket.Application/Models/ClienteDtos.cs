namespace MiniMarket.Application.Models;

public class ClienteDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? Documento { get; set; }
    public decimal? LimiteCredito { get; set; }
    public bool Activo { get; set; }

    // Lo fiado menos lo abonado. Negativa: la tienda le debe al cliente
    public decimal Deuda { get; set; }
}

// Lo que llega del formulario de crear y editar
public class ClienteGuardarDto
{
    public string Nombre { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? Documento { get; set; }
    public decimal? LimiteCredito { get; set; }
}

// La "libreta" de un cliente: sus datos y todo lo que ha pasado
public class CuentaClienteDto
{
    public ClienteDto Cliente { get; set; } = new();
    public List<MovimientoCuentaDto> Movimientos { get; set; } = new();
}

// Una línea de la libreta: una venta fiada o un abono
public class MovimientoCuentaDto
{
    // Solo en los abonos, para poder anularlos
    public int? AbonoId { get; set; }
    public DateTime Fecha { get; set; }
    public string Concepto { get; set; } = string.Empty;
    public string Usuario { get; set; } = string.Empty;

    // Positivo sube la deuda (fiado), negativo la baja (abono)
    public decimal Monto { get; set; }

    // Cuánto debía después de este movimiento
    public decimal Saldo { get; set; }
    public string? MotivoAnulacion { get; set; }
    public bool Anulado { get; set; }
}