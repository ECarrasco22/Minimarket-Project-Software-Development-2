using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Models
{
    public class ResultadoOperacion
    {
        public bool Exitoso { get; set; }
        public List<string> Errores { get; set; } = new();
        public int? Id { get; set; }

        public static ResultadoOperacion Ok() => new() { Exitoso = true };

        public static ResultadoOperacion Ok(int id) => new() { Exitoso = true, Id = id };

        public static ResultadoOperacion Fallo(params string[] errores)
            => new() { Exitoso = false, Errores = errores.ToList() };
    }
}
