using MiniMarket.Application.Models;

namespace MiniMarket.Application.Interfaces;

public interface IDemoService
{
    // Crea una tienda con datos inventados y su Admin
    Task<ResultadoDemo> CrearAsync();
}