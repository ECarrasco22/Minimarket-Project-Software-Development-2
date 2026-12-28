using MiniMarket.Application.Models;

namespace MiniMarket.Web.Models;

public class FacturaViewModel
{
    public DatosFiscalesDto Tienda { get; set; } = new();
    public VentaDetalleDto Venta { get; set; } = new();
}