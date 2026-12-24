using System;

namespace MiniMarket.Domain.Entities
{
    public class Suplidor : EntidadDeTienda
    {

        public string Nombre { get; set; } = string.Empty;
        public string? Telefono { get; set; }
        public string? Correo { get; set; }
        public bool Activo { get; set; } = true;
    }
}
