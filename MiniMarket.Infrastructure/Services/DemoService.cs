using System.Data.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Infrastructure.Demo;
using MiniMarket.Infrastructure.Identity;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

// Quien prueba el sistema recibe su propia tienda con datos inventados.
// Así nadie ve ni daña lo que hace otro visitante
public class DemoService : IDemoService
{
    private const int DiasDeVentas = 30;
    private const int VentasPorDia = 25;

    // Cada tienda ocupa alrededor de 1 MB y la base gratis tiene 1 GB
    private const int MaximoDeTiendas = 150;
    private static readonly TimeSpan Duracion = TimeSpan.FromHours(24);

    private readonly AppDbContext _db;
    private readonly CargadorDemo _cargador;
    private readonly ILogger<DemoService> _log;

    public DemoService(AppDbContext db, UserManager<ApplicationUser> usuarios, ILogger<DemoService> log)
    {
        _db = db;
        _cargador = new CargadorDemo(db, usuarios);
        _log = log;
    }

    // ==========================================
    // CREAR LA TIENDA DEL VISITANTE
    // ==========================================
    public async Task<ResultadoDemo> CrearAsync()
    {
        await BorrarVencidasAsync();

        if (await _db.Tiendas.CountAsync(t => t.EsDemo) >= MaximoDeTiendas)
        {
            return ResultadoDemo.Fallo(
                "Hay muchas personas probando ahora. Inténtalo más tarde o registra tu propia tienda.");
        }

        var ahora = DateTime.UtcNow;
        await using var transaccion = await _db.Database.BeginTransactionAsync();

        var tienda = new Tienda
        {
            Nombre = "Colmado de ejemplo",
            Rnc = "000000000",
            Direccion = "Calle de Ejemplo 10, Santo Domingo",
            Telefono = "809-555-0110",
            EsDemo = true
        };
        _db.Tiendas.Add(tienda);
        await _db.SaveChangesAsync();   // aquí se genera tienda.Id

        // El correo no se puede repetir, por eso lleva el número de la tienda
        var equipo = new EquipoDemo(
            await _cargador.CrearUsuarioAsync(tienda, "Visitante", $"admin{tienda.Id}@demo.example", Roles.Admin),
            await _cargador.CrearUsuarioAsync(tienda, "Cajera de la mañana", $"caja1.{tienda.Id}@demo.example", Roles.Caja),
            await _cargador.CrearUsuarioAsync(tienda, "Cajero de la tarde", $"caja2.{tienda.Id}@demo.example", Roles.Caja));

        await _cargador.LlenarAsync(tienda.Id, equipo, ahora, DiasDeVentas, VentasPorDia, _ => { });
        await transaccion.CommitAsync();

        return ResultadoDemo.Ok(equipo.Admin);
    }

    // ==========================================
    // BORRAR LAS QUE YA VENCIERON
    // ==========================================
    private async Task BorrarVencidasAsync()
    {
        // La base en memoria de las pruebas no sabe borrar en bloque
        if (!_db.Database.IsRelational())
        {
            return;
        }

        var limite = DateTime.UtcNow - Duracion;

        try
        {
            // Diez por visita: así nadie espera por una limpieza larga
            var ids = await _db.Tiendas
                .Where(t => t.EsDemo && t.FechaCreacion < limite)
                .OrderBy(t => t.Id)
                .Select(t => t.Id)
                .Take(10)
                .ToListAsync();

            if (ids.Count == 0)
            {
                return;
            }

            // El orden importa: primero lo que apunta a otras tablas.
            // Los detalles se borran solos con su venta o su compra
            await BorrarDeAsync<MovimientoCaja>(ids);
            await BorrarDeAsync<Caja>(ids);
            await BorrarDeAsync<MovimientoInventario>(ids);
            await BorrarDeAsync<Abono>(ids);
            await BorrarDeAsync<Venta>(ids);
            await BorrarDeAsync<Compra>(ids);
            await BorrarDeAsync<Producto>(ids);
            await BorrarDeAsync<Categoria>(ids);
            await BorrarDeAsync<Cliente>(ids);
            await BorrarDeAsync<Suplidor>(ids);
            await BorrarDeAsync<SecuenciaComprobante>(ids);
            await _db.Users.Where(u => ids.Contains(u.TiendaId)).ExecuteDeleteAsync();
            await _db.Tiendas.Where(t => ids.Contains(t.Id)).ExecuteDeleteAsync();
        }
        catch (DbException ex)
        {
            // Si dos visitas limpian a la vez, la próxima termina el trabajo
            _log.LogWarning(ex, "No se pudieron borrar las tiendas de ejemplo vencidas.");
        }
    }

    // Aquí no hay tienda activa, por eso se quita el filtro y se nombran las tiendas
    private Task<int> BorrarDeAsync<T>(List<int> ids) where T : EntidadDeTienda
        => _db.Set<T>().IgnoreQueryFilters().Where(e => ids.Contains(e.TiendaId)).ExecuteDeleteAsync();
}