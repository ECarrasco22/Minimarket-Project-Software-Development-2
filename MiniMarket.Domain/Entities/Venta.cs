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

        // A quién se le fió. null en las demás formas de pago
        public int? ClienteId { get; set; }
        public Cliente? Cliente { get; set; }

        // Ncf queda en null si la tienda no usaba comprobantes.
        // El vencimiento y los datos del cliente solo se llenan en crédito fiscal
        public TipoComprobante? TipoComprobante { get; set; }
        public string? Ncf { get; set; }
        public DateOnly? VenceNcf { get; set; }
        public string? RncCliente { get; set; }
        public string? NombreFiscal { get; set; }

        // Si FechaAnulacion tiene valor, la venta está anulada
        public DateTime? FechaAnulacion { get; set; }
        public string? UsuarioAnulacionId { get; set; }
        public string? MotivoAnulacion { get; set; }

        public ICollection<DetalleVenta> Detalles { get; set; } = new List<DetalleVenta>();

    }
}