using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Models
{
    public class SuplidorDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string? Telefono { get; set; }
        public string? Correo { get; set; }
        public bool Activo { get; set; }
        public int CantidadCompras { get; set; }
    }
}
