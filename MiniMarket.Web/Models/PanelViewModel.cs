using MiniMarket.Application.Models;

namespace MiniMarket.Web.Models;

public class PanelViewModel
{
    public PanelDto Resumen { get; set; } = new();
    public List<ProductoDto> StockBajo { get; set; } = new();
    public List<VentaListadoDto> UltimasVentas { get; set; } = new();
}