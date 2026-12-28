using MiniMarket.Application.Models;

namespace MiniMarket.Application.Interfaces;

public interface IFacturacionService
{
    // Los datos de la tienda actual y sus secuencias
    Task<DatosFiscalesDto> ObtenerDatosAsync();
    Task<ResultadoOperacion> GuardarDatosAsync(string? rnc, string? direccion, string? telefono);

    // Reemplaza la secuencia que hubiera de ese tipo
    Task<ResultadoOperacion> RegistrarSecuenciaAsync(RegistrarSecuenciaDto datos);

    // inicioDelDiaUtc: las 12:00 a. m. de ese día en República Dominicana, en UTC
    Task<ResumenDiaDto> ResumenDelDiaAsync(DateTime inicioDelDiaUtc);
}