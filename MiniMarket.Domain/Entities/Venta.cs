using System;

namespace MiniMarket.Domain.Entities
{
    public class Venta : EntidadDeTienda
    {

        public int Numero { get; set; }
        public DateTime Fecha { get; set; } = DateTime.UtcNow;
        public decimal Total { get; set; }
        public string UsuarioId { get; set; } = string.Empty;
        public ICollection<DetalleVenta> Detalles { get; set; } = new List<DetalleVenta>();

    }
}
