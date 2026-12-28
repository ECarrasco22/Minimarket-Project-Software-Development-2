using MiniMarket.Application.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Interfaces
{
    public interface IVentaService
    {
        Task<ResultadoVenta> ConfirmarAsync(ConfirmarVentaDto datos, string usuarioId);

        // Regresa el stock y deja la venta en el historial. Solo la usa el Admin
        Task<ResultadoOperacion> AnularAsync(int id, string? motivo, string usuarioId);

        // usuarioId = null: todas las ventas (Admin). Con valor: solo las de ese usuario (Caja)
        Task<List<VentaListadoDto>> ListarAsync(string? usuarioId, int limite = 100);
        Task<VentaDetalleDto?> ObtenerAsync(int id, string? usuarioId);
    }
}