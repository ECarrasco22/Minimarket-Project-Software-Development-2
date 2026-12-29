namespace MiniMarket.Application.Models;

// Por cuál columna se ordena la lista de productos
public enum OrdenProductos
{
    Unidades,
    Vendido,
    Ganancia
}

// Todo lo que muestra la pantalla de análisis. Nada cuenta las ventas anuladas
public class AnalisisDto
{
    public int Ventas { get; set; }
    public decimal Total { get; set; }

    // Lo vendido en la misma cantidad de días, justo antes de este período
    public decimal TotalAnterior { get; set; }

    // null si ninguna línea tiene los datos para calcularla
    public decimal? Ganancia { get; set; }

    // Lo vendido en líneas viejas, sin costo o sin ITBIS guardado. No entra en la ganancia
    public decimal VendidoSinDatos { get; set; }

    public List<PuntoDto> PorFecha { get; set; } = new();
    public List<PuntoDto> PorHora { get; set; } = new();
    public List<ProductoVendidoDto> Productos { get; set; } = new();
    public List<ProductoSinMovimientoDto> SinMovimiento { get; set; } = new();

    // De todos los productos sin movimiento, no solo de los que salen en la lista
    public int CantidadSinMovimiento { get; set; }
    public decimal DineroParado { get; set; }
}

// Una columna de un gráfico
public class PuntoDto
{
    public string Etiqueta { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public int Ventas { get; set; }
}

public class ProductoVendidoDto
{
    public string Nombre { get; set; } = string.Empty;
    public int Unidades { get; set; }
    public decimal Vendido { get; set; }
    public decimal? Ganancia { get; set; }
}

public class ProductoSinMovimientoDto
{
    public string Nombre { get; set; } = string.Empty;
    public int Stock { get; set; }

    // El stock por lo que costó: dinero que está en el estante
    public decimal Dinero { get; set; }

    // null si nunca se ha vendido
    public DateTime? UltimaVenta { get; set; }
}