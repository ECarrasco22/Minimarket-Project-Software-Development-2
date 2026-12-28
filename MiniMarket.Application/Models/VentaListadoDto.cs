using MiniMarket.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Models
{
    public class VentaListadoDto
    {
        public int Id { get; set; }
        public int Numero { get; set; }
        public string? Ncf { get; set; }
        public DateTime Fecha { get; set; }
        public decimal Total { get; set; }
        public FormaPago FormaPago { get; set; }
        public string? Cliente { get; set; }
        public bool Anulada { get; set; }
        public int Articulos { get; set; }
        public string Vendedor { get; set; } = string.Empty;
    }
}