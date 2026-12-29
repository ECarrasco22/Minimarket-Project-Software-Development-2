using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Constants;
using MiniMarket.Domain.Entities;
using MiniMarket.Infrastructure.Identity;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Demo;

// BORRA TODA LA BASE DE DATOS (todas las tiendas y todos los usuarios)
// y la llena con una tienda de ejemplo. Solo usa EF Core, sin SQL escrito a mano,
// para que sirva con cualquier motor de base de datos
public class CargadorDemo
{
    public const string CorreoAdmin = "admin@colmify.example";
    public const string CorreoManana = "caja1@colmify.example";
    public const string CorreoTarde = "caja2@colmify.example";

    private const int DiasDeVentas = 180;
    private const int VentasPorDia = 120;

    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _usuarios;

    public CargadorDemo(AppDbContext db, UserManager<ApplicationUser> usuarios)
    {
        _db = db;
        _usuarios = usuarios;
    }

    public async Task CargarAsync(string password, DateTime ahoraUtc, Action<string> avisar)
    {
        // Una sola transacción: si algo falla, los datos de antes siguen ahí
        await using var transaccion = await _db.Database.BeginTransactionAsync();

        avisar("Borrando los datos actuales...");
        await BorrarTodoAsync();

        avisar("Creando la tienda, los usuarios y el catálogo...");
        var tienda = new Tienda
        {
            Nombre = "Colmado y Frituras La Poderosa",
            Rnc = "000000000",
            Direccion = "Calle de Ejemplo 45, Santo Domingo",
            Telefono = "809-555-0100",
            FechaCreacion = ahoraUtc.AddDays(-DiasDeVentas)
        };
        _db.Tiendas.Add(tienda);
        await _db.SaveChangesAsync();

        var equipo = new EquipoDemo(
            await CrearUsuarioAsync(tienda, "María Adames", CorreoAdmin, Roles.Admin, password),
            await CrearUsuarioAsync(tienda, "Sócrates Paulino", CorreoManana, Roles.Caja, password),
            await CrearUsuarioAsync(tienda, "Yudelka Rosario", CorreoTarde, Roles.Caja, password));

        await LlenarAsync(tienda.Id, equipo, ahoraUtc, DiasDeVentas, VentasPorDia, avisar);
        await transaccion.CommitAsync();
    }

    // ==========================================
    // LLENAR UNA TIENDA
    // ==========================================

    // No borra nada ni abre transacción: eso lo decide quien la llama
    public async Task LlenarAsync(
        int tiendaId, EquipoDemo equipo, DateTime ahoraUtc, int dias, int ventasPorDia, Action<string> avisar)
    {
        var catalogo = new CatalogoDemo();
        _db.AddRange(catalogo.Categorias);
        _db.AddRange(catalogo.Suplidores);
        _db.AddRange(catalogo.Productos.Select(p => p.Producto));
        _db.AddRange(catalogo.Clientes);
        await GuardarAsync(tiendaId);   // aquí se generan los Id que usa el simulador

        avisar($"Simulando {dias} días de ventas...");
        var demo = new SimuladorDemo(catalogo, equipo, ahoraUtc, dias, ventasPorDia);
        demo.Simular();

        // Los productos terminaron con otro stock y otro costo
        _db.Add(demo.Consumo);
        _db.Add(demo.CreditoFiscal);
        await GuardarAsync(tiendaId);
        _db.ChangeTracker.Clear();

        avisar($"Guardando {demo.Compras.Count:N0} compras y {demo.Ventas.Count:N0} ventas. Esto tarda...");
        await GuardarPorPartesAsync(demo.Compras, tiendaId);
        await GuardarPorPartesAsync(demo.Ventas, tiendaId);

        avisar($"Guardando {demo.Movimientos.Count:N0} movimientos de inventario...");

        foreach (var m in demo.Movimientos)
        {
            // Las ventas y compras ya se guardaron: ahora sí tienen Id
            m.Movimiento.VentaId = m.Venta?.Id;
            m.Movimiento.CompraId = m.Compra?.Id;
        }

        await GuardarPorPartesAsync(demo.Movimientos.Select(m => m.Movimiento), tiendaId);

        avisar("Guardando la caja y los abonos...");
        await GuardarPorPartesAsync(demo.Cajas, tiendaId, porParte: 20);
        await GuardarPorPartesAsync(demo.Abonos, tiendaId);
    }

    // ==========================================
    // BORRAR
    // ==========================================
    private async Task BorrarTodoAsync()
    {
        // Primero lo que depende de otros, al final lo que otros necesitan
        await VaciarAsync<MovimientoCaja>();
        await VaciarAsync<Caja>();
        await VaciarAsync<MovimientoInventario>();
        await VaciarAsync<Abono>();
        await VaciarAsync<DetalleVenta>();
        await VaciarAsync<Venta>();
        await VaciarAsync<DetalleCompra>();
        await VaciarAsync<Compra>();
        await VaciarAsync<Producto>();
        await VaciarAsync<Categoria>();
        await VaciarAsync<Suplidor>();
        await VaciarAsync<Cliente>();
        await VaciarAsync<SecuenciaComprobante>();
        await VaciarAsync<ApplicationUser>();
        await VaciarAsync<Tienda>();
    }

    // IgnoreQueryFilters: sin él, el filtro por tienda escondería las filas y no borraría nada
    private Task VaciarAsync<T>() where T : class
        => _db.Set<T>().IgnoreQueryFilters().ExecuteDeleteAsync();

    // ==========================================
    // GUARDAR
    // ==========================================
    // Sin contraseña, a la cuenta no se puede entrar desde el inicio de sesión
    public async Task<string> CrearUsuarioAsync(
        Tienda tienda, string nombre, string correo, string rol, string? password = null)
    {
        var usuario = new ApplicationUser
        {
            UserName = correo,
            Email = correo,
            Nombre = nombre,
            TiendaId = tienda.Id
        };

        Revisar(password == null
            ? await _usuarios.CreateAsync(usuario)
            : await _usuarios.CreateAsync(usuario, password));
        Revisar(await _usuarios.AddToRoleAsync(usuario, rol));

        return usuario.Id;
    }

    private static void Revisar(IdentityResult resultado)
    {
        if (!resultado.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", resultado.Errors.Select(e => e.Description)));
        }
    }

    // Aquí nadie ha iniciado sesión, así que la tienda se pone a mano
    private async Task GuardarAsync(int tiendaId)
    {
        foreach (var entrada in _db.ChangeTracker.Entries<EntidadDeTienda>())
        {
            if (entrada.State == EntityState.Added)
            {
                entrada.Entity.TiendaId = tiendaId;
            }
        }

        await _db.SaveChangesAsync();
    }

    // De 500 en 500 y soltando lo guardado: con todo a la vez, EF Core se pone muy lento
    private async Task GuardarPorPartesAsync<T>(IEnumerable<T> filas, int tiendaId, int porParte = 500)
        where T : EntidadDeTienda
    {
        foreach (var parte in filas.Chunk(porParte))
        {
            _db.AddRange(parte);
            await GuardarAsync(tiendaId);
            _db.ChangeTracker.Clear();
        }
    }
}