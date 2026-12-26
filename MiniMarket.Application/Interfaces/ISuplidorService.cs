using MiniMarket.Application.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Interfaces
{
    public interface ISuplidorService
    {
        Task<List<SuplidorDto>> ListarAsync(string? busqueda, bool soloActivos);
        Task<SuplidorDto?> ObtenerAsync(int id);
        Task<ResultadoOperacion> CrearAsync(SuplidorGuardarDto datos);
        Task<ResultadoOperacion> ActualizarAsync(int id, SuplidorGuardarDto datos);
        Task<ResultadoOperacion> CambiarEstadoAsync(int id, bool activo);
        Task<ResultadoOperacion> EliminarAsync(int id);
    }
}
