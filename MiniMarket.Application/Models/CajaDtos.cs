using MiniMarket.Domain.Enums;

namespace MiniMarket.Application.Models;

public class CajaDto
{
    public int Id { get; set; }
    public DateTime FechaApertura { get; set; }
    public string AbiertaPor { get; set; } = string.Empty;
    public decimal MontoInicial { get; set; }

    // null mientras está abierta
    public DateTime? FechaCierre { get; set; }
    public string? CerradaPor { get; set; }
    public decimal? MontoContado { get; set; }
    public string? Nota { get; set; }

    // Lo que debería haber: el monto inicial más todos los movimientos
    public decimal Esperado { get; set; }

    // Positiva: sobra. Negativa: falta. null: todavía no se ha contado
    public decimal? Diferencia => MontoContado - Esperado;

    // Solo se llena al pedir una caja, no en el historial
    public List<MovimientoCajaDto> Movimientos { get; set; } = new();
}

public class MovimientoCajaDto
{
    public DateTime Fecha { get; set; }
    public TipoMovimientoCaja Tipo { get; set; }
    public string Concepto { get; set; } = string.Empty;
    public decimal Monto { get; set; }
    public string Usuario { get; set; } = string.Empty;
}