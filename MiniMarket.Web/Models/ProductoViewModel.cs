using System.ComponentModel.DataAnnotations;
using MiniMarket.Domain.Enums;

namespace MiniMarket.Web.Models;

public class ProductoViewModel
{
    public int Id { get; set; }

    [StringLength(50, ErrorMessage = "El código no puede superar los 50 caracteres.")]
    [Display(Name = "Código")]
    public string? Codigo { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(150, ErrorMessage = "El nombre no puede superar los 150 caracteres.")]
    [Display(Name = "Nombre")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "La descripción no puede superar los 500 caracteres.")]
    [Display(Name = "Descripción")]
    public string? Descripcion { get; set; }

    [Required(ErrorMessage = "El precio de venta es obligatorio.")]
    [Range(0.01, 999999999, ErrorMessage = "El precio de venta debe ser mayor que 0.")]
    [Display(Name = "Precio de venta")]
    public decimal PrecioVenta { get; set; }

    [Display(Name = "ITBIS")]
    public TasaItbis TasaItbis { get; set; } = TasaItbis.General;

    [Required(ErrorMessage = "El costo de compra es obligatorio.")]
    [Range(0.01, 999999999, ErrorMessage = "El costo de compra debe ser mayor que 0.")]
    [Display(Name = "Costo de compra")]
    public decimal CostoCompra { get; set; }

    [Required(ErrorMessage = "El stock inicial es obligatorio.")]
    [Range(0, 1000000, ErrorMessage = "El stock inicial no puede ser negativo.")]
    [Display(Name = "Stock inicial")]
    public int StockInicial { get; set; }

    [Required(ErrorMessage = "El stock mínimo es obligatorio.")]
    [Range(0, 1000000, ErrorMessage = "El stock mínimo no puede ser negativo.")]
    [Display(Name = "Stock mínimo (alerta)")]
    public int StockMinimo { get; set; } = 5;

    [Display(Name = "Categoría")]
    public int? CategoriaId { get; set; }

    // Solo para mostrar en Editar. El servicio lo ignora
    public int StockActual { get; set; }
}