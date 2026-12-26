using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Models
{
    public class ResultadoRegistro
    {
        public bool Exitoso { get; set; }
        public List<string> Errores { get; set; } = new();
    }
}
