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
    }
}
