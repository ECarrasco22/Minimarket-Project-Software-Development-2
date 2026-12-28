using MiniMarket.Domain.Enums;
using System;

namespace MiniMarket.Domain.Entities
{
    public class Venta : EntidadDeTienda
    {

        public int Numero { get; set; }
        public DateTime Fecha { get; set; } = DateTime.UtcNow;
        public decimal Total { get; set; }
        public FormaPago FormaPago { get; set; } = FormaPago.Efectivo;

        // Con cuánto pagó el cliente. Solo se llena si pagó en efectivo
        public decimal? MontoRecibido { get; set; }
        public string UsuarioId { get; set; } = string.Empty;
        public ICollection<DetalleVenta> Detalles { get; set; } = new List<DetalleVenta>();

    }
}
