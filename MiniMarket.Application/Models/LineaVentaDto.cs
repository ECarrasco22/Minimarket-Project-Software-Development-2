using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Models
{
    public class LineaVentaDto
    {
        public string Producto { get; set; } = string.Empty;
        public string? Codigo { get; set; }
        public int Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal Subtotal { get; set; }

        // null en las ventas de antes de guardar el ITBIS
        public int? PorcentajeItbis { get; set; }
        public decimal? Itbis { get; set; }
    }
}