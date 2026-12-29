using MiniMarket.Application.Models;

namespace MiniMarket.Application.Interfaces;

public interface IAnalisisService
{
    // Las dos fechas son días de República Dominicana, y las dos se incluyen
    Task<AnalisisDto> ObtenerAsync(DateOnly desde, DateOnly hasta, OrdenProductos orden);
}