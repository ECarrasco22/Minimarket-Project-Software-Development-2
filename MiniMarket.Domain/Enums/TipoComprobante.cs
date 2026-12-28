namespace MiniMarket.Domain.Enums;

// El número de cada uno es el código de la DGII: 1 forma "B01" y 2 forma "B02"
public enum TipoComprobante
{
    CreditoFiscal = 1,
    Consumo = 2
}

public static class TipoComprobanteExtensions
{
    public static string Nombre(this TipoComprobante tipo)
        => tipo == TipoComprobante.CreditoFiscal ? "Factura de crédito fiscal" : "Factura de consumo";

    // La letra B, dos dígitos del tipo y ocho de la secuencia: B0200000001
    public static string FormarNcf(this TipoComprobante tipo, int numero)
        => $"B{(int)tipo:00}{numero:00000000}";
}