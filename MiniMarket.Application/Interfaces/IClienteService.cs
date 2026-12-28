using MiniMarket.Application.Models;
using MiniMarket.Domain.Enums;

namespace MiniMarket.Application.Interfaces;

public interface IClienteService
{
    Task<List<ClienteDto>> ListarAsync(string? busqueda, bool soloActivos);
    Task<ClienteDto?> ObtenerAsync(int id);
    Task<ResultadoOperacion> CrearAsync(ClienteGuardarDto datos);
    Task<ResultadoOperacion> ActualizarAsync(int id, ClienteGuardarDto datos);
    Task<ResultadoOperacion> CambiarEstadoAsync(int id, bool activo);

    Task<CuentaClienteDto?> ObtenerCuentaAsync(int id);
    Task<ResultadoOperacion> AbonarAsync(int clienteId, decimal monto, FormaPago forma, string usuarioId);

    // Solo la usa el Admin. Si sale bien, Id trae el cliente
    Task<ResultadoOperacion> AnularAbonoAsync(int abonoId, string? motivo, string usuarioId);
}