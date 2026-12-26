using MiniMarket.Application.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Interfaces
{
    public interface ICategoriaService
    {
        Task<List<CategoriaDto>> ListarAsync(string? busqueda, bool soloActivas);
        Task<CategoriaDto?> ObtenerAsync(int id);
        Task<ResultadoOperacion> CrearAsync(string nombre);
        Task<ResultadoOperacion> ActualizarAsync(int id, string nombre);
        Task<ResultadoOperacion> CambiarEstadoAsync(int id, bool activo);
        Task<ResultadoOperacion> EliminarAsync(int id);
    }
}
