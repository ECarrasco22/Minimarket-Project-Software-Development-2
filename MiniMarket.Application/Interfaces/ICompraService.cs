using System;
using System.Collections.Generic;
using System.Text;
using static MiniMarket.Application.Models.CompraDto;

namespace MiniMarket.Application.Interfaces
{
    public interface ICompraService
    {
        Task<ResultadoCompra> ConfirmarAsync(ConfirmarCompraDto datos, string usuarioId);
        Task<List<CompraListadoDto>> ListarAsync();
        Task<CompraDetalleDto?> ObtenerAsync(int id);
    }
}
