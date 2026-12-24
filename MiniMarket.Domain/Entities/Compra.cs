using System;


namespace MiniMarket.Domain.Entities;

public class Compra : EntidadDeTienda
{	
        public int Numero { get; set; }
        public DateTime Fecha { get; set; } = DateTime.UtcNow;
        public decimal Total { get; set; }
        public int? SuplidorId { get; set; }
        public Suplidor? Suplidor { get; set; }
        public string? NombreSuplidor { get; set; }
        public string UsuarioId { get; set; } = string.Empty;
        public ICollection<DetalleCompra> Detalles { get; set; } = new List<DetalleCompra>();
    
}