using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Identity;

public class RegistroTiendaService : IRegistroTiendaService
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public RegistroTiendaService(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<ResultadoRegistro> RegistrarAsync(RegistroTiendaDto datos)
    {
        await using var transaccion = await _db.Database.BeginTransactionAsync();

        // 1. Crear la tienda
        var tienda = new Tienda
        {
            Nombre = datos.NombreTienda,
            Direccion = datos.Direccion,
            Telefono = datos.Telefono
        };
        _db.Tiendas.Add(tienda);
        await _db.SaveChangesAsync();   // aquí se genera tienda.Id

        // 2. Crear el usuario Admin de esa tienda
        var usuario = new ApplicationUser
        {
            UserName = datos.Correo,
            Email = datos.Correo,
            Nombre = datos.NombreAdmin,
            TiendaId = tienda.Id,
            Activo = true
        };

        var crear = await _userManager.CreateAsync(usuario, datos.Password);
        if (!crear.Succeeded)
        {
            await transaccion.RollbackAsync();
            return Fallo(crear.Errors.Select(e => e.Description).Distinct());
        }

        // 3. Asignarle el rol Admin
        var rol = await _userManager.AddToRoleAsync(usuario, Roles.Admin);
        if (!rol.Succeeded)
        {
            await transaccion.RollbackAsync();
            return Fallo(rol.Errors.Select(e => e.Description));
        }

        await transaccion.CommitAsync();
        return new ResultadoRegistro { Exitoso = true };
    }

    private static ResultadoRegistro Fallo(IEnumerable<string> errores)
    {
        var resultado = new ResultadoRegistro { Exitoso = false };
        foreach (var error in errores)
        {
            resultado.Errores.Add(error);
        }
        return resultado;
    }
}