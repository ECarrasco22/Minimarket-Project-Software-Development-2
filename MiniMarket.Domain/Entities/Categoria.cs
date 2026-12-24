using System;

using System;

namespace MiniMarket.Domain.Entities;

public class Categoria : EntidadDeTienda
{
	
	
		public string Nombre { get; set; } = string.Empty;
		public bool Activo { get; set; } = true;
		public ICollection<Producto> Productos { get; set; } = new List<Producto>();
	
}