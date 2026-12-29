using MiniMarket.Application.Models;

namespace MiniMarket.Web.Models;

public class AnalisisViewModel
{
    public DateOnly Desde { get; set; }
    public DateOnly Hasta { get; set; }
    public OrdenProductos Orden { get; set; }
    public AnalisisDto Datos { get; set; } = new();
}