using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Models
{
    public class VentaDetalleDto
    {
        public int Id { get; set; }
        public int Numero { get; set; }
        public DateTime Fecha { get; set; }
        public decimal Total { get; set; }
        public string Vendedor { get; set; } = string.Empty;
        public List<LineaVentaDto> Lineas { get; set; } = new();
    }
}
