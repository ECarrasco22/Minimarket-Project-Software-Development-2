using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Interfaces
{
    public interface ICurrentTenant
    {
        int? TiendaId { get; }

    }
}
