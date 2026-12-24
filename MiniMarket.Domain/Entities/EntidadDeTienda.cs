using System;

namespace MiniMarket.Domain.Entities
{
    public abstract class EntidadDeTienda
    {
        public int Id { get; set; }
        public int TiendaId { get; set; }
    }
}

