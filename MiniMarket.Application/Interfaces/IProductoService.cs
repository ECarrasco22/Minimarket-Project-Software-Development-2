using MiniMarket.Application.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Interfaces
{
    public interface IProductoService
    {
        // Sin costo. Lo usan el Caja y, más adelante, el buscador de Ventas
        Task<List<ProductoDto>> ListarAsync(string? busqueda, int? categoriaId, bool soloActivos, int? limite = null, bool soloStockBajo = false);

        // Con costo. Solo para pantallas de Admin
        Task<List<ProductoAdminDto>> ListarAdminAsync(string? busqueda, int? categoriaId, bool soloActivos = false, int? limite = null);
        Task<ProductoAdminDto?> ObtenerAdminAsync(int id);

        Task<ResultadoOperacion> CrearAsync(ProductoGuardarDto datos, string usuarioId);
        Task<ResultadoOperacion> ActualizarAsync(int id, ProductoGuardarDto datos);
        Task<ResultadoOperacion> CambiarEstadoAsync(int id, bool activo);
    }
}
