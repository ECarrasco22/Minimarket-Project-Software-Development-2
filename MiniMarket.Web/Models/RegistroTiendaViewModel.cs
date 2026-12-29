using System.ComponentModel.DataAnnotations;

namespace MiniMarket.Web.Models
{
    public class RegistroTiendaViewModel
    {
        [Required(ErrorMessage = "El nombre de la tienda es obligatorio.")]
        [StringLength(150, ErrorMessage = "El nombre de la tienda no puede superar los 150 caracteres.")]
        [Display(Name = "Nombre de la tienda")]
        public string NombreTienda { get; set; } = string.Empty;


        [StringLength(250, ErrorMessage = "La dirección no puede superar los 250 caracteres.")]
        [Display(Name = "Dirección")]
        public string? Direccion { get; set; }


        [StringLength(30, ErrorMessage = "El teléfono no puede superar los 30 caracteres.")]
        [Display(Name = "Teléfono")]
        public string? Telefono { get; set; }


        [Required(ErrorMessage = "Tu nombre es obligatorio.")]
        [StringLength(150, ErrorMessage = "Tu nombre no puede superar los 150 caracteres.")]
        [Display(Name = "Tu nombre")]
        public string NombreAdmin { get; set; } = string.Empty;


        [Required(ErrorMessage = "El correo electrónico es obligatorio.")]
        [EmailAddress(ErrorMessage = "El correo electrónico no es válido.")]
        [Display(Name = "Correo electrónico")]
        public string Correo { get; set; } = string.Empty;


        [Required(ErrorMessage = "La contraseña es obligatoria.")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "La contraseña debe tener al menos 6 caracteres.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña")]
        public string Password { get; set; } = string.Empty;


        [DataType(DataType.Password)]
        [Required(ErrorMessage = "Confirma la contraseña.")]
        [Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden.")]
        [Display(Name = "Confirmar contraseña")]
        public string ConfirmarPassword { get; set; } = string.Empty;
    }
}
