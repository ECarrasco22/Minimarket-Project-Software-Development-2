using MiniMarket.Domain.Enums;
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
        public FormaPago FormaPago { get; set; }
        public decimal? MontoRecibido { get; set; }

        // No se guarda en la base de datos: se calcula con los otros dos
        public decimal? Devuelta => MontoRecibido - Total;

        public string Vendedor { get; set; } = string.Empty;

        // Solo en las ventas fiadas
        public string? Cliente { get; set; }

        // null si la venta no tiene comprobante
        public TipoComprobante? TipoComprobante { get; set; }
        public string? Ncf { get; set; }
        public DateOnly? VenceNcf { get; set; }
        public string? RncCliente { get; set; }
        public string? NombreFiscal { get; set; }

        // Los tres quedan en null si la venta no está anulada
        public DateTime? FechaAnulacion { get; set; }
        public string? AnuladaPor { get; set; }
        public string? MotivoAnulacion { get; set; }

        public List<LineaVentaDto> Lineas { get; set; } = new();
    }
}