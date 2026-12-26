using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

public class SuplidorService : ISuplidorService
{
    private readonly AppDbContext _db;

    public SuplidorService(AppDbContext db)
    {
        _db = db;
    }

    // Convierte "" o "   " en null
    private static string? LimpiarTexto(string? texto)
        => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    // ==========================================
    // LISTAR (con búsqueda)
    // ==========================================
    public async Task<List<SuplidorDto>> ListarAsync(string? busqueda, bool soloActivos)
    {
        var consulta = _db.Suplidores.AsNoTracking();

        if (soloActivos)
        {
            consulta = consulta.Where(s => s.Activo);
        }

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var texto = busqueda.Trim();
            consulta = consulta.Where(s =>
                s.Nombre.Contains(texto) ||
                (s.Telefono != null && s.Telefono.Contains(texto)) ||
                (s.Correo != null && s.Correo.Contains(texto)));
        }

        return await consulta
            .OrderBy(s => s.Nombre)
            .Select(s => new SuplidorDto
            {
                Id = s.Id,
                Nombre = s.Nombre,
                Telefono = s.Telefono,
                Correo = s.Correo,
                Activo = s.Activo,
                CantidadCompras = _db.Compras.Count(c => c.SuplidorId == s.Id)
            })
            .ToListAsync();
    }

    // ==========================================
    // OBTENER UNO
    // ==========================================
    public async Task<SuplidorDto?> ObtenerAsync(int id)
    {
        return await _db.Suplidores
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SuplidorDto
            {
                Id = s.Id,
                Nombre = s.Nombre,
                Telefono = s.Telefono,
                Correo = s.Correo,
                Activo = s.Activo,
                CantidadCompras = _db.Compras.Count(c => c.SuplidorId == s.Id)
            })
            .FirstOrDefaultAsync();
    }

    // ==========================================
    // CREAR
    // ==========================================
    public async Task<ResultadoOperacion> CrearAsync(SuplidorGuardarDto datos)
    {
        if (string.IsNullOrWhiteSpace(datos.Nombre))
        {
            return ResultadoOperacion.Fallo("El nombre es obligatorio.");
        }

        var nombre = datos.Nombre.Trim();

        if (await _db.Suplidores.AnyAsync(s => s.Nombre == nombre))
        {
            return ResultadoOperacion.Fallo("Ya existe un suplidor con ese nombre.");
        }

        _db.Suplidores.Add(new Suplidor
        {
            Nombre = nombre,
            Telefono = LimpiarTexto(datos.Telefono),
            Correo = LimpiarTexto(datos.Correo),
            Activo = true
        });

        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok();
    }

    // ==========================================
    // ACTUALIZAR
    // ==========================================
    public async Task<ResultadoOperacion> ActualizarAsync(int id, SuplidorGuardarDto datos)
    {
        var suplidor = await _db.Suplidores.FirstOrDefaultAsync(s => s.Id == id);

        if (suplidor == null)
        {
            return ResultadoOperacion.Fallo("Suplidor no encontrado.");
        }

        if (string.IsNullOrWhiteSpace(datos.Nombre))
        {
            return ResultadoOperacion.Fallo("El nombre es obligatorio.");
        }

        var nombre = datos.Nombre.Trim();

        if (await _db.Suplidores.AnyAsync(s => s.Nombre == nombre && s.Id != id))
        {
            return ResultadoOperacion.Fallo("Ya existe un suplidor con ese nombre.");
        }

        suplidor.Nombre = nombre;
        suplidor.Telefono = LimpiarTexto(datos.Telefono);
        suplidor.Correo = LimpiarTexto(datos.Correo);

        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok();
    }

    // ==========================================
    // ACTIVAR / DESACTIVAR
    // ==========================================
    public async Task<ResultadoOperacion> CambiarEstadoAsync(int id, bool activo)
    {
        var suplidor = await _db.Suplidores.FirstOrDefaultAsync(s => s.Id == id);

        if (suplidor == null)
        {
            return ResultadoOperacion.Fallo("Suplidor no encontrado.");
        }

        suplidor.Activo = activo;
        await _db.SaveChangesAsync();

        return ResultadoOperacion.Ok();
    }

    // ==========================================
    // ELIMINAR (solo si no tiene compras)
    // ==========================================
    public async Task<ResultadoOperacion> EliminarAsync(int id)
    {
        var suplidor = await _db.Suplidores.FirstOrDefaultAsync(s => s.Id == id);

        if (suplidor == null)
        {
            return ResultadoOperacion.Fallo("Suplidor no encontrado.");
        }

        if (await _db.Compras.AnyAsync(c => c.SuplidorId == id))
        {
            return ResultadoOperacion.Fallo(
                "No se puede eliminar: el suplidor tiene compras registradas. Puedes desactivarlo.");
        }

        _db.Suplidores.Remove(suplidor);
        await _db.SaveChangesAsync();

        return ResultadoOperacion.Ok();
    }
}