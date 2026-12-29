using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace MiniMarket.Infrastructure.Persistence;

internal static class ChoqueExtensions
{
    // Dos operaciones simultáneas chocaron. Según el momento, el error llega
    // al guardar (DbUpdateException), al leer o al confirmar (DbException)
    public static bool EsChoque(this Exception ex)
        => ex is DbUpdateException or DbException
            || ex.InnerException is DbUpdateException or DbException;
}