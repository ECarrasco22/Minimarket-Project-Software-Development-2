using MiniMarket.Application.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Interfaces
{
    public interface IVentaService
    {
        Task<ResultadoVenta> ConfirmarAsync(List<ItemVentaDto> items, string usuarioId);

        // usuarioId = null: todas las ventas (Admin). Con valor: solo las de ese usuario (Caja)
        Task<List<VentaListadoDto>> ListarAsync(string? usuarioId, int limite = 100);
        Task<VentaDetalleDto?> ObtenerAsync(int id, string? usuarioId);
    }
}
