using System;
using System.Collections.Generic;
using System.Text;
using MiniMarket.Application.Models;

namespace MiniMarket.Application.Interfaces
{
    public interface IRegistroTiendaService
    {
        Task<ResultadoRegistro> RegistrarAsync(RegistroTiendaDto datos);
    }
}
