using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Infrastructure.Identity
{
    public class ApplicationUser : IdentityUser
    {
        public int TiendaId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public bool Activo { get; set; } = true;

    }
}
