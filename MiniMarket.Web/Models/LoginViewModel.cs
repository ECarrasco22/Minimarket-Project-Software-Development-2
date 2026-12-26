using System.ComponentModel.DataAnnotations;

namespace MiniMarket.Web.Models
{
    public class LoginViewModel
    {

        [Required(ErrorMessage = "El correo es obligatorio.")]
        [EmailAddress(ErrorMessage = "El correo no es válido.")]
        [Display(Name = "Correo electrónico")]
        public string Correo { get; set; } = string.Empty;


        [Required(ErrorMessage = "La contraseña es obligatoria.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña")]
        public string Password { get; set; } = string.Empty;


        [Display(Name = "Recordarme")]
        public bool Recordarme { get; set; }
    }
}
