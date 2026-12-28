using System;
using System.Collections.Generic;
using System.Text;
using MiniMarket.Domain.Enums;

namespace MiniMarket.Application.Models
{
    public class ProductoGuardarDto
    {
        public string? Codigo { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string? Descripcion { get; set; }
        public decimal PrecioVenta { get; set; }
        public TasaItbis TasaItbis { get; set; } = TasaItbis.General;
        public decimal CostoCompra { get; set; }
        public int StockInicial { get; set; }
        public int StockMinimo { get; set; } = 5;
        public int? CategoriaId { get; set; }
    }
}