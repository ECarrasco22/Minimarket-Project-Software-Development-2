using System;
using System.Collections.Generic;
using System.Text;
using MiniMarket.Domain.Enums;

namespace MiniMarket.Application.Models
{
    public class ProductoDto
    {
        public int Id { get; set; }
        public string? Codigo { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string? Descripcion { get; set; }
        public string? CategoriaNombre { get; set; }
        public decimal PrecioVenta { get; set; }
        public TasaItbis TasaItbis { get; set; }
        public int StockActual { get; set; }
        public int StockMinimo { get; set; }
        public bool Activo { get; set; }
        public bool StockBajo => StockActual <= StockMinimo;

    }
}