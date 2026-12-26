using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Models
{
    public class RegistroTiendaDto
    {
        public string NombreTienda { get; set; } = string.Empty;
        public string? Direccion { get; set; }
        public string? Telefono { get; set; }
        public string NombreAdmin { get; set; } = string.Empty;
        public string Correo { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }
    
}
