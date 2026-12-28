using System;
using MiniMarket.Domain.Enums;

namespace MiniMarket.Domain.Entities
{
    public class Producto : EntidadDeTienda
    {
        public string? Codigo { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string? Descripcion { get; set; }
        public decimal PrecioVenta { get; set; }
        public decimal CostoCompra { get; set; }
        public TasaItbis TasaItbis { get; set; } = TasaItbis.General;
        public int StockActual { get; set; }
        public int StockMinimo { get; set; } = 5;
        public bool Activo { get; set; } = true;
        public int? CategoriaId { get; set; }
        public Categoria? Categoria { get; set; }
    }

}