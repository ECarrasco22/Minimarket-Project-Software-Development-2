using System.Data;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

public class VentaService : IVentaService
{
    // Una devuelta mayor que esto casi siempre es un error al escribir el monto,
    // o el lector de códigos de barras escribiendo en ese campo
    private const decimal DevueltaMaxima = 10_000m;

    private readonly AppDbContext _db;

    public VentaService(AppDbContext db)
    {
        _db = db;
    }

    // ==========================================
    // CONFIRMAR UNA VENTA
    // ==========================================
    public async Task<ResultadoVenta> ConfirmarAsync(ConfirmarVentaDto datos, string usuarioId)
    {
        // 1. Validaciones básicas
        var items = datos.Items;

        if (items == null || items.Count == 0)
        {
            return ResultadoVenta.Fallo("Agrega al menos un producto a la venta.");
        }

        if (items.Any(i => i.Cantidad <= 0))
        {
            return ResultadoVenta.Fallo("Todas las cantidades deben ser mayores que 0.");
        }

        if (!Enum.IsDefined(datos.FormaPago))
        {
            return ResultadoVenta.Fallo("Elige una forma de pago válida.");
        }

        // 2. Si el mismo producto viene en dos líneas, se suman
        var lineas = items
            .GroupBy(i => i.ProductoId)
            .Select(g => new { ProductoId = g.Key, Cantidad = g.Sum(i => i.Cantidad) })
            .ToList();

        // 3. Transacción. En SQL Server usa el nivel más estricto; en las pruebas
        //    (base en memoria) ese nivel no existe, por eso la comprobación
        await using var transaccion = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : await _db.Database.BeginTransactionAsync();

        try
        {
            // 4. Cargar los productos (el filtro global ya limita a esta tienda)
            var ids = lineas.Select(l => l.ProductoId).ToList();
            var productos = await _db.Productos
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            // 5. Validar existencia, estado y stock de TODAS las líneas
            var errores = new List<string>();

            foreach (var linea in lineas)
            {
                if (!productos.TryGetValue(linea.ProductoId, out var producto))
                {
                    errores.Add("Uno de los productos ya no existe.");
                    continue;
                }

                if (!producto.Activo)
                {
                    errores.Add($"El producto \"{producto.Nombre}\" está inactivo.");
                    continue;
                }

                if (linea.Cantidad > producto.StockActual)
                {
                    errores.Add($"Stock insuficiente de \"{producto.Nombre}\". Disponible: {producto.StockActual}.");
                }
            }

            if (errores.Count > 0)
            {
                await transaccion.RollbackAsync();
                return ResultadoVenta.Fallo(errores.ToArray());
            }

            // 6. Revisar el pago antes de tocar el stock. El total lo calcula el servidor
            var total = lineas.Sum(l => productos[l.ProductoId].PrecioVenta * l.Cantidad);
            decimal? montoRecibido = null;

            if (datos.FormaPago == FormaPago.Efectivo)
            {
                var errorPago = RevisarEfectivo(datos.MontoRecibido, total);

                if (errorPago != null)
                {
                    await transaccion.RollbackAsync();
                    return ResultadoVenta.Fallo(errorPago);
                }

                montoRecibido = datos.MontoRecibido;
            }

            // 7. Número consecutivo dentro de la tienda
            var ultimo = await _db.Ventas.MaxAsync(v => (int?)v.Numero) ?? 0;

            // 8. Crear la venta con sus detalles. El precio sale de la base de datos
            var venta = new Venta
            {
                Numero = ultimo + 1,
                Fecha = DateTime.UtcNow,
                UsuarioId = usuarioId,
                Total = total,
                FormaPago = datos.FormaPago,
                MontoRecibido = montoRecibido
            };

            foreach (var linea in lineas)
            {
                var producto = productos[linea.ProductoId];

                venta.Detalles.Add(new DetalleVenta
                {
                    Producto = producto,
                    Cantidad = linea.Cantidad,
                    PrecioUnitario = producto.PrecioVenta,
                    Subtotal = producto.PrecioVenta * linea.Cantidad
                });

                producto.StockActual -= linea.Cantidad;
            }

            _db.Ventas.Add(venta);
            await _db.SaveChangesAsync();   // aquí se genera venta.Id

            // 9. Un movimiento de inventario por cada producto vendido
            foreach (var linea in lineas)
            {
                var producto = productos[linea.ProductoId];

                _db.MovimientosInventario.Add(new MovimientoInventario
                {
                    Producto = producto,
                    Tipo = TipoMovimiento.Venta,
                    Cantidad = -linea.Cantidad,
                    StockResultante = producto.StockActual,
                    VentaId = venta.Id,
                    UsuarioId = usuarioId,
                    Fecha = venta.Fecha
                });
            }

            await _db.SaveChangesAsync();

            await transaccion.CommitAsync();
            return ResultadoVenta.Ok(venta.Id, venta.Numero, venta.Total, montoRecibido - total);
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.InnerException is DbUpdateException)
        {
            // Dos operaciones simultáneas chocaron (número repetido o bloqueo).
            // Al salir del método, "await using" deshace la transacción
            return ResultadoVenta.Fallo(
                "No se pudo guardar la venta porque otra operación modificó los datos al mismo tiempo. Inténtalo de nuevo.");
        }
    }

    // Devuelve el mensaje de error, o null si el pago está bien
    private static string? RevisarEfectivo(decimal? recibido, decimal total)
    {
        if (recibido == null)
        {
            return "Escribe con cuánto paga el cliente.";
        }

        if (recibido != Math.Round(recibido.Value, 2))
        {
            return "El monto recibido solo puede tener dos decimales.";
        }

        if (recibido < total)
        {
            return $"El monto recibido no alcanza. El total es RD$ {total:N2}.";
        }

        if (recibido - total > DevueltaMaxima)
        {
            return "La devuelta es demasiado alta. Revisa el monto recibido.";
        }

        return null;
    }

    // ==========================================
    // HISTORIAL
    // ==========================================
    public async Task<List<VentaListadoDto>> ListarAsync(string? usuarioId, int limite = 100)
    {
        var consulta = _db.Ventas.AsNoTracking();

        if (usuarioId != null)
        {
            consulta = consulta.Where(v => v.UsuarioId == usuarioId);
        }

        var ventas = await consulta
            .OrderByDescending(v => v.Numero)
            .Take(limite)
            .Select(v => new
            {
                v.Id,
                v.Numero,
                v.Fecha,
                v.Total,
                v.FormaPago,
                v.UsuarioId,
                Articulos = v.Detalles.Sum(d => d.Cantidad)
            })
            .ToListAsync();

        var nombres = await NombresDeUsuariosAsync(
            ventas.Select(v => v.UsuarioId).Distinct().ToList());

        return ventas.Select(v => new VentaListadoDto
        {
            Id = v.Id,
            Numero = v.Numero,
            Fecha = v.Fecha,
            Total = v.Total,
            FormaPago = v.FormaPago,
            Articulos = v.Articulos,
            Vendedor = nombres.GetValueOrDefault(v.UsuarioId, "—")
        }).ToList();
    }

    // ==========================================
    // DETALLE DE UNA VENTA
    // ==========================================
    public async Task<VentaDetalleDto?> ObtenerAsync(int id, string? usuarioId)
    {
        var venta = await _db.Ventas
            .AsNoTracking()
            .Where(v => v.Id == id && (usuarioId == null || v.UsuarioId == usuarioId))
            .Select(v => new
            {
                v.Id,
                v.Numero,
                v.Fecha,
                v.Total,
                v.FormaPago,
                v.MontoRecibido,
                v.UsuarioId,
                Lineas = v.Detalles.Select(d => new LineaVentaDto
                {
                    Producto = d.Producto.Nombre,
                    Codigo = d.Producto.Codigo,
                    Cantidad = d.Cantidad,
                    PrecioUnitario = d.PrecioUnitario,
                    Subtotal = d.Subtotal
                }).ToList()
            })
            .FirstOrDefaultAsync();

        if (venta == null)
        {
            return null;
        }

        var nombres = await NombresDeUsuariosAsync(new List<string> { venta.UsuarioId });

        return new VentaDetalleDto
        {
            Id = venta.Id,
            Numero = venta.Numero,
            Fecha = venta.Fecha,
            Total = venta.Total,
            FormaPago = venta.FormaPago,
            MontoRecibido = venta.MontoRecibido,
            Vendedor = nombres.GetValueOrDefault(venta.UsuarioId, "—"),
            Lineas = venta.Lineas
        };
    }

    // ==========================================
    // AYUDA: nombres de los vendedores
    // ==========================================
    private async Task<Dictionary<string, string>> NombresDeUsuariosAsync(List<string> ids)
    {
        return await _db.Users
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre);
    }
}