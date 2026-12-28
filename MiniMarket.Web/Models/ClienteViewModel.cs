using System.ComponentModel.DataAnnotations;

namespace MiniMarket.Web.Models;

public class ClienteViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(150, ErrorMessage = "El nombre no puede superar los 150 caracteres.")]
    [Display(Name = "Nombre")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(30, ErrorMessage = "El teléfono no puede superar los 30 caracteres.")]
    [Display(Name = "Teléfono")]
    public string? Telefono { get; set; }

    [StringLength(20, ErrorMessage = "El documento no puede superar los 20 caracteres.")]
    [Display(Name = "Cédula o RNC (opcional)")]
    public string? Documento { get; set; }

    [Range(0, 1000000, ErrorMessage = "El límite debe estar entre 0 y 1,000,000.")]
    [Display(Name = "Límite de fiado (opcional)")]
    public decimal? LimiteCredito { get; set; }
}