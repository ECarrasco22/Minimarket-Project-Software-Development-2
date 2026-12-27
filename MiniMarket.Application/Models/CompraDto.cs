using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Models
{
    public class CompraDto
    {
        // Lo que envía el navegador por cada línea
        public class ItemCompraDto
        {
            public int ProductoId { get; set; }
            public int Cantidad { get; set; }
            public decimal CostoUnitario { get; set; }
        }

        // Lo que envía el navegador al confirmar
        public class ConfirmarCompraDto
        {
            public int? SuplidorId { get; set; }
            public string? NombreSuplidor { get; set; }
            public List<ItemCompraDto> Items { get; set; } = new();
        }

        public class ResultadoCompra
        {
            public bool Exitoso { get; set; }
            public List<string> Errores { get; set; } = new();
            public int CompraId { get; set; }
            public int Numero { get; set; }
            public decimal Total { get; set; }

            public static ResultadoCompra Ok(int compraId, int numero, decimal total)
                => new() { Exitoso = true, CompraId = compraId, Numero = numero, Total = total };

            public static ResultadoCompra Fallo(params string[] errores)
                => new() { Exitoso = false, Errores = errores.Distinct().ToList() };
        }

        public class CompraListadoDto
        {
            public int Id { get; set; }
            public int Numero { get; set; }
            public DateTime Fecha { get; set; }
            public string Suplidor { get; set; } = string.Empty;
            public string RegistradaPor { get; set; } = string.Empty;
            public int Articulos { get; set; }
            public decimal Total { get; set; }
        }

        public class LineaCompraDto
        {
            public string Producto { get; set; } = string.Empty;
            public string? Codigo { get; set; }
            public int Cantidad { get; set; }
            public decimal CostoUnitario { get; set; }
            public decimal Subtotal { get; set; }
        }

        public class CompraDetalleDto
        {
            public int Id { get; set; }
            public int Numero { get; set; }
            public DateTime Fecha { get; set; }
            public string Suplidor { get; set; } = string.Empty;
            public string RegistradaPor { get; set; } = string.Empty;
            public decimal Total { get; set; }
            public List<LineaCompraDto> Lineas { get; set; } = new();
        }
    }
}
