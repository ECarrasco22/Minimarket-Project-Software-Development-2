using MiniMarket.Domain.Enums;

namespace MiniMarket.Application.Models;

// Lo que sale en el encabezado de la factura, y las secuencias de la tienda
public class DatosFiscalesDto
{
    public string Nombre { get; set; } = string.Empty;
    public string? Rnc { get; set; }
    public string? Direccion { get; set; }
    public string? Telefono { get; set; }
    public List<SecuenciaDto> Secuencias { get; set; } = new();

    // null si no se ha registrado ese tipo
    public SecuenciaDto? Secuencia(TipoComprobante tipo) => Secuencias.FirstOrDefault(s => s.Tipo == tipo);
}

public class SecuenciaDto
{
    public TipoComprobante Tipo { get; set; }
    public int Desde { get; set; }
    public int Hasta { get; set; }
    public int Siguiente { get; set; }
    public DateOnly? Vence { get; set; }
    public bool Vencida { get; set; }

    public int Quedan => Hasta - Siguiente + 1;
}

public class RegistrarSecuenciaDto
{
    public TipoComprobante Tipo { get; set; }
    public int Desde { get; set; }
    public int Hasta { get; set; }
    public DateOnly? Vence { get; set; }
}

// Las ventas de un día. Los totales no cuentan las anuladas
public class ResumenDiaDto
{
    public int Ventas { get; set; }
    public decimal Total { get; set; }
    public int Anuladas { get; set; }
    public List<ResumenPagoDto> Pagos { get; set; } = new();
    public List<ResumenItbisDto> Itbis { get; set; } = new();
    public List<ResumenComprobanteDto> Comprobantes { get; set; } = new();
}

public class ResumenPagoDto
{
    public FormaPago FormaPago { get; set; }
    public int Ventas { get; set; }
    public decimal Total { get; set; }
}

public class ResumenItbisDto
{
    // 0 es exento. null: ventas de antes de guardar el ITBIS
    public int? Porcentaje { get; set; }
    public decimal Base { get; set; }
    public decimal Itbis { get; set; }
}

public class ResumenComprobanteDto
{
    public TipoComprobante Tipo { get; set; }
    public string Primero { get; set; } = string.Empty;
    public string Ultimo { get; set; } = string.Empty;

    // Un comprobante anulado también gasta su número
    public int Emitidos { get; set; }
    public List<string> Anulados { get; set; } = new();
    public decimal Total { get; set; }
}