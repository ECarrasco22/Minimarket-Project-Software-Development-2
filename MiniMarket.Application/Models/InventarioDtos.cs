using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Models;

// Lo que llega del formulario de ajuste
public class AjusteInventarioDto
{
    public int ProductoId { get; set; }

    // true = entrada (suma stock), false = salida (resta stock)
    public bool EsEntrada { get; set; }

    // Siempre positiva: el signo lo pone el servicio según EsEntrada
    public int Cantidad { get; set; }
    public string Motivo { get; set; } = string.Empty;
}

// Una fila del historial de movimientos
public class MovimientoListadoDto
{
    public DateTime Fecha { get; set; }
    public string Producto { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    public int Cantidad { get; set; }
    public int StockResultante { get; set; }
    public string? Motivo { get; set; }
    public string Usuario { get; set; } = string.Empty;
}
