using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Identity;

public class UsuarioService : IUsuarioService
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentTenant _tenant;

    public UsuarioService(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        ICurrentTenant tenant)
    {
        _db = db;
        _userManager = userManager;
        _tenant = tenant;
    }

    // Si no hay tienda activa, se detiene todo: nunca se consulta "sin filtro"
    private int TiendaActual =>
        _tenant.TiendaId ?? throw new InvalidOperationException("No hay una tienda activa.");

    // ==========================================
    // LISTAR
    // ==========================================
    public async Task<List<UsuarioDto>> ListarAsync()
    {
        var tiendaId = TiendaActual;

        var usuarios = await _userManager.Users
            .Where(u => u.TiendaId == tiendaId)
            .OrderBy(u => u.Nombre)
            .ToListAsync();

        var lista = new List<UsuarioDto>();

        foreach (var u in usuarios)
        {
            var roles = await _userManager.GetRolesAsync(u);

            lista.Add(new UsuarioDto
            {
                Id = u.Id,
                Nombre = u.Nombre,
                Correo = u.Email ?? string.Empty,
                Rol = roles.FirstOrDefault() ?? "-",
                Activo = u.Activo
            });
        }

        return lista;
    }

    // ==========================================
    // CREAR CAJERO
    // ==========================================
    public async Task<ResultadoOperacion> CrearCajeroAsync(CrearCajeroDto datos)
    {
        var tiendaId = TiendaActual;

        await using var transaccion = await _db.Database.BeginTransactionAsync();

        var usuario = new ApplicationUser
        {
            UserName = datos.Correo,
            Email = datos.Correo,
            Nombre = datos.Nombre,
            TiendaId = tiendaId,
            Activo = true
        };

        var crear = await _userManager.CreateAsync(usuario, datos.Password);
        if (!crear.Succeeded)
        {
            await transaccion.RollbackAsync();
            return ResultadoOperacion.Fallo(
                crear.Errors.Select(e => e.Description).Distinct().ToArray());
        }

        var rol = await _userManager.AddToRoleAsync(usuario, Roles.Caja);
        if (!rol.Succeeded)
        {
            await transaccion.RollbackAsync();
            return ResultadoOperacion.Fallo(
                rol.Errors.Select(e => e.Description).Distinct().ToArray());
        }

        await transaccion.CommitAsync();
        return ResultadoOperacion.Ok();
    }

    // ==========================================
    // ACTIVAR / DESACTIVAR
    // ==========================================
    public async Task<ResultadoOperacion> CambiarEstadoAsync(
        string usuarioId, bool activo, string usuarioActualId)
    {
        var tiendaId = TiendaActual;

        // Se busca por Id Y por tienda: así nadie toca usuarios de otra tienda
        var usuario = await _userManager.Users
            .FirstOrDefaultAsync(u => u.Id == usuarioId && u.TiendaId == tiendaId);

        if (usuario == null)
        {
            return ResultadoOperacion.Fallo("Usuario no encontrado.");
        }

        if (!activo && usuario.Id == usuarioActualId)
        {
            return ResultadoOperacion.Fallo("No puedes desactivar tu propia cuenta.");
        }

        usuario.Activo = activo;

        var actualizar = await _userManager.UpdateAsync(usuario);
        if (!actualizar.Succeeded)
        {
            return ResultadoOperacion.Fallo(
                actualizar.Errors.Select(e => e.Description).ToArray());
        }

        // Invalida la cookie actual del usuario desactivado
        if (!activo)
        {
            await _userManager.UpdateSecurityStampAsync(usuario);
        }

        return ResultadoOperacion.Ok();
    }
}