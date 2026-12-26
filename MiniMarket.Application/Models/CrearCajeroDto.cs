using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Models
{
    public class CrearCajeroDto
    {
        public string Nombre { get; set; } = string.Empty;
        public string Correo { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }
}
