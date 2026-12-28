using System;

namespace MiniMarket.Domain.Entities
{
    public class DetalleVenta : EntidadDeTienda
    {

        public int VentaId { get; set; }
        public Venta Venta { get; set; } = null!;
        public int ProductoId { get; set; }
        public Producto Producto { get; set; } = null!;
        public int Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal Subtotal { get; set; }

        // Lo que costaba el producto ese día. null en las ventas anteriores a esta columna
        public decimal? CostoUnitario { get; set; }

        // El ITBIS que ya va dentro del subtotal, con la tasa de ese día (0 = exento).
        // null en las ventas anteriores a estas columnas
        public int? PorcentajeItbis { get; set; }
        public decimal? Itbis { get; set; }

    }
}