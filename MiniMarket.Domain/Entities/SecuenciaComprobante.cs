using MiniMarket.Domain.Enums;

namespace MiniMarket.Domain.Entities;

// El rango de números que la DGII autoriza a una tienda. Hay una por tipo
public class SecuenciaComprobante : EntidadDeTienda
{
    public TipoComprobante Tipo { get; set; }
    public int Desde { get; set; }
    public int Hasta { get; set; }

    // El próximo número que se va a usar
    public int Siguiente { get; set; }

    // Solo en crédito fiscal. Las facturas de consumo no muestran vencimiento
    public DateOnly? Vence { get; set; }
}