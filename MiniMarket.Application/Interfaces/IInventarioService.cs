using System;
using System.Collections.Generic;
using System.Text;
using MiniMarket.Application.Models;

namespace MiniMarket.Application.Interfaces;

    public interface IInventarioService
    {
        Task<ResultadoOperacion> AjustarAsync(AjusteInventarioDto datos, string usuarioId);

        // productoId = null: movimientos de todos los productos
        Task<List<MovimientoListadoDto>> ListarMovimientosAsync(int? productoId);

    }

