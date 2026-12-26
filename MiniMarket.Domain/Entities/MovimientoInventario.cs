using MiniMarket.Domain.Enums;

namespace MiniMarket.Domain.Entities 
{
    public class MovimientoInventario : EntidadDeTienda
    {

        public int ProductoId { get; set; }
        public Producto Producto { get; set; } = null!;
        public TipoMovimiento Tipo { get; set; }
        public int Cantidad { get; set; }
        public int StockResultante { get; set; }
        public string? Motivo { get; set; }
        public int? VentaId { get; set; }
        public int? CompraId { get; set; }
        public DateTime Fecha { get; set; } = DateTime.UtcNow;
        public string UsuarioId { get; set; } = string.Empty;

    }
}

