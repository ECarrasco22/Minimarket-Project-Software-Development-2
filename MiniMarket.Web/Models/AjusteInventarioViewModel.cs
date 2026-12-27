using System.ComponentModel.DataAnnotations;

namespace MiniMarket.Web.Models;

public class AjusteInventarioViewModel
{
    public int ProductoId { get; set; }

    [Required(ErrorMessage = "Selecciona si es entrada o salida.")]
    [Display(Name = "Tipo de ajuste")]
    public bool? EsEntrada { get; set; }

    [Required(ErrorMessage = "La cantidad es obligatoria.")]
    [Range(1, 1000000, ErrorMessage = "La cantidad debe ser mayor que 0.")]
    [Display(Name = "Cantidad")]
    public int? Cantidad { get; set; }

    [Required(ErrorMessage = "El motivo es obligatorio.")]
    [StringLength(250, ErrorMessage = "El motivo no puede superar los 250 caracteres.")]
    [Display(Name = "Motivo")]
    public string Motivo { get; set; } = string.Empty;

    // Solo para mostrar. El controlador los vuelve a leer de la base de datos
    public string ProductoNombre { get; set; } = string.Empty;
    public int StockActual { get; set; }
}