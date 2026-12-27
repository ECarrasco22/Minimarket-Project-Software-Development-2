using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace MiniMarket.Application.Models
{
    public class ResultadoVenta
    {
        public bool Exitoso { get; set; }
        public List<string> Errores { get; set; } = new();
        public int VentaId { get; set; }
        public int Numero { get; set; }
        public decimal Total { get; set; }

        public static ResultadoVenta Ok(int ventaId, int numero, decimal total)
            => new() { Exitoso = true, VentaId = ventaId, Numero = numero, Total = total };

        public static ResultadoVenta Fallo(params string[] errores)
            => new() { Exitoso = false, Errores = errores.Distinct().ToList() };
    }
}
