using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

public class CategoriaService : ICategoriaService
{
    private readonly AppDbContext _db;

    public CategoriaService(AppDbContext db)
    {
        _db = db;
    }

    // ==========================================
    // LISTAR (con búsqueda)
    // ==========================================
    public async Task<List<CategoriaDto>> ListarAsync(string? busqueda, bool soloActivas)
    {
        var consulta = _db.Categorias.AsNoTracking();

        if (soloActivas)
        {
            consulta = consulta.Where(c => c.Activo);
        }

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var texto = busqueda.Trim();
            consulta = consulta.Where(c => c.Nombre.Contains(texto));
        }

        return await consulta
            .OrderBy(c => c.Nombre)
            .Select(c => new CategoriaDto
            {
                Id = c.Id,
                Nombre = c.Nombre,
                Activo = c.Activo,
                CantidadProductos = c.Productos.Count
            })
            .ToListAsync();
    }

    // ==========================================
    // OBTENER UNA
    // ==========================================
    public async Task<CategoriaDto?> ObtenerAsync(int id)
    {
        return await _db.Categorias
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoriaDto
            {
                Id = c.Id,
                Nombre = c.Nombre,
                Activo = c.Activo,
                CantidadProductos = c.Productos.Count
            })
            .FirstOrDefaultAsync();
    }

    // ==========================================
    // CREAR
    // ==========================================
    public async Task<ResultadoOperacion> CrearAsync(string nombre)
    {
        var nombreLimpio = nombre.Trim();

        if (await _db.Categorias.AnyAsync(c => c.Nombre == nombreLimpio))
        {
            return ResultadoOperacion.Fallo("Ya existe una categoría con ese nombre.");
        }

        _db.Categorias.Add(new Categoria { Nombre = nombreLimpio });
        await _db.SaveChangesAsync();

        return ResultadoOperacion.Ok();
    }

    // ==========================================
    // ACTUALIZAR
    // ==========================================
    public async Task<ResultadoOperacion> ActualizarAsync(int id, string nombre)
    {
        var categoria = await _db.Categorias.FirstOrDefaultAsync(c => c.Id == id);

        if (categoria == null)
        {
            return ResultadoOperacion.Fallo("Categoría no encontrada.");
        }

        var nombreLimpio = nombre.Trim();

        if (await _db.Categorias.AnyAsync(c => c.Nombre == nombreLimpio && c.Id != id))
        {
            return ResultadoOperacion.Fallo("Ya existe una categoría con ese nombre.");
        }

        categoria.Nombre = nombreLimpio;
        await _db.SaveChangesAsync();

        return ResultadoOperacion.Ok();
    }

    // ==========================================
    // ACTIVAR / DESACTIVAR
    // ==========================================
    public async Task<ResultadoOperacion> CambiarEstadoAsync(int id, bool activo)
    {
        var categoria = await _db.Categorias.FirstOrDefaultAsync(c => c.Id == id);

        if (categoria == null)
        {
            return ResultadoOperacion.Fallo("Categoría no encontrada.");
        }

        categoria.Activo = activo;
        await _db.SaveChangesAsync();

        return ResultadoOperacion.Ok();
    }

    // ==========================================
    // ELIMINAR (solo si no tiene productos)
    // ==========================================
    public async Task<ResultadoOperacion> EliminarAsync(int id)
    {
        var categoria = await _db.Categorias.FirstOrDefaultAsync(c => c.Id == id);

        if (categoria == null)
        {
            return ResultadoOperacion.Fallo("Categoría no encontrada.");
        }

        if (await _db.Productos.AnyAsync(p => p.CategoriaId == id))
        {
            return ResultadoOperacion.Fallo(
                "No se puede eliminar: la categoría tiene productos. Puedes desactivarla.");
        }

        _db.Categorias.Remove(categoria);
        await _db.SaveChangesAsync();

        return ResultadoOperacion.Ok();
    }
}