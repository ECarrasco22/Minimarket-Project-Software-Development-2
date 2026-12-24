using System;


namespace MiniMarket.Domain.Entities;

public class DetalleCompra : EntidadDeTienda
{     
        public int CompraId { get; set; }
        public Compra Compra { get; set; } = null!;
        public int ProductoId { get; set; }
        public Producto Producto { get; set; } = null!;
        public int Cantidad { get; set; }
        public decimal CostoUnitario { get; set; }
        public decimal Subtotal { get; set; }
    
}