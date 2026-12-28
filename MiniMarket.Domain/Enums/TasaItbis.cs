using System.ComponentModel.DataAnnotations;

namespace MiniMarket.Domain.Enums;

// General va primero a propósito: es el valor por defecto en C# y en la base de datos
public enum TasaItbis
{
    [Display(Name = "18 % (general)")]
    General,

    [Display(Name = "16 % (reducida)")]
    Reducida,

    [Display(Name = "Exento")]
    Exento
}

public static class ItbisExtensions
{
    public static int Porcentaje(this TasaItbis tasa) => tasa switch
    {
        TasaItbis.General => 18,
        TasaItbis.Reducida => 16,
        _ => 0
    };

    // El precio ya incluye el ITBIS: aquí se separa, no se suma.
    // 118 con 18 % son 100 de base y 18 de impuesto
    public static decimal ItbisIncluido(this decimal monto, int porcentaje)
        => monto - Math.Round(monto * 100 / (100 + porcentaje), 2, MidpointRounding.AwayFromZero);
}