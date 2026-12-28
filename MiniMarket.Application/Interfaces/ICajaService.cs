using MiniMarket.Application.Models;

namespace MiniMarket.Application.Interfaces;

public interface ICajaService
{
    // La caja abierta de la tienda, o null si está cerrada
    Task<CajaDto?> ObtenerAbiertaAsync();
    Task<CajaDto?> ObtenerAsync(int id);

    // Las cajas cerradas, de la más reciente a la más vieja
    Task<List<CajaDto>> ListarCerradasAsync(int limite = 100);

    Task<ResultadoOperacion> AbrirAsync(decimal montoInicial, string usuarioId);

    // Efectivo que entra o sale sin ser una venta: cambio, hielo, un suplidor
    Task<ResultadoOperacion> RegistrarMovimientoAsync(
        bool esEntrada, decimal monto, string? motivo, string usuarioId);

    // Si sale bien, Id trae la caja que se cerró
    Task<ResultadoOperacion> CerrarAsync(decimal contado, string? nota, string usuarioId);
}