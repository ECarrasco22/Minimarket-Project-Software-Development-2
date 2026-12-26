using System;
using System.Collections.Generic;
using System.Text;
using MiniMarket.Application.Models;

namespace MiniMarket.Application.Interfaces
{
    public interface IUsuarioService
    {
        Task<List<UsuarioDto>> ListarAsync();
        Task<ResultadoOperacion> CrearCajeroAsync(CrearCajeroDto datos);
        Task<ResultadoOperacion> CambiarEstadoAsync(string usuarioId, bool activo, string usuarioActualId);
    }
}
