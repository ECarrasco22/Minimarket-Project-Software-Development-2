using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;
using System.Data;
using static MiniMarket.Application.Models.CompraDto;

namespace MiniMarket.Infrastructure.Services;

public class CompraService : ICompraService
{
    private readonly AppDbContext _db;

    public CompraService(AppDbContext db)
    {
        _db = db;
    }

    private static string? LimpiarTexto(string? texto)
        => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    // ==========================================
    // CONFIRMAR UNA COMPRA
    // ==========================================
    public async Task<ResultadoCompra> ConfirmarAsync(ConfirmarCompraDto datos, string usuarioId)
    {
        var items = datos.Items ?? new List<ItemCompraDto>();

        // 1. Validaciones básicas (no necesitan la base de datos)
        if (items.Count == 0)
        {
            return ResultadoCompra.Fallo("Agrega al menos un producto a la compra.");
        }

        if (items.Any(i => i.Cantidad <= 0))
        {
            return ResultadoCompra.Fallo("Todas las cantidades deben ser mayores que 0.");
        }

        if (items.Any(i => i.CostoUnitario <= 0))
        {
            return ResultadoCompra.Fallo("Todos los costos deben ser mayores que 0.");
        }

        if (items.GroupBy(i => i.ProductoId).Any(g => g.Count() > 1))
        {
            return ResultadoCompra.Fallo("Hay productos repetidos en la compra.");
        }

        var nombreLibre = LimpiarTexto(datos.NombreSuplidor);

        if (datos.SuplidorId == null && nombreLibre == null)
        {
            return ResultadoCompra.Fallo("Selecciona un suplidor o escribe su nombre.");
        }

        if (nombreLibre != null && nombreLibre.Length > 150)
        {
            return ResultadoCompra.Fallo("El nombre del suplidor no puede superar los 150 caracteres.");
        }

        // 2. Transacción (igual que en Ventas)
        await using var transaccion = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : await _db.Database.BeginTransactionAsync();

        try
        {
            // 3. Suplidor: de la lista (se guarda su nombre) o nombre libre
            string nombreSuplidor;

            if (datos.SuplidorId.HasValue)
            {
                var suplidor = await _db.Suplidores
                    .FirstOrDefaultAsync(s => s.Id == datos.SuplidorId.Value);

                if (suplidor == null)
                {
                    await transaccion.RollbackAsync();
                    return ResultadoCompra.Fallo("El suplidor seleccionado no existe.");
                }

                if (!suplidor.Activo)
                {
                    await transaccion.RollbackAsync();
                    return ResultadoCompra.Fallo("El suplidor seleccionado está inactivo.");
                }

                nombreSuplidor = suplidor.Nombre;
            }
            else
            {
                nombreSuplidor = nombreLibre!;
            }

            // 4. Cargar y validar los productos
            var ids = items.Select(i => i.ProductoId).ToList();
            var productos = await _db.Productos
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            var errores = new List<string>();

            foreach (var item in items)
            {
                if (!productos.TryGetValue(item.ProductoId, out var producto))
                {
                    errores.Add("Uno de los productos ya no existe.");
                }
                else if (!producto.Activo)
                {
                    errores.Add($"El producto \"{producto.Nombre}\" está inactivo. Actívalo antes de comprarlo.");
                }
            }

            if (errores.Count > 0)
            {
                await transaccion.RollbackAsync();
                return ResultadoCompra.Fallo(errores.ToArray());
            }

            // 5. Número consecutivo dentro de la tienda
            var ultimo = await _db.Compras.MaxAsync(c => (int?)c.Numero) ?? 0;

            // 6. Crear la compra y sumar el stock
            var compra = new Compra
            {
                Numero = ultimo + 1,
                Fecha = DateTime.UtcNow,
                SuplidorId = datos.SuplidorId,
                NombreSuplidor = nombreSuplidor,
                UsuarioId = usuarioId
            };

            foreach (var item in items)
            {
                var producto = productos[item.ProductoId];

                compra.Detalles.Add(new DetalleCompra
                {
                    Producto = producto,
                    Cantidad = item.Cantidad,
                    CostoUnitario = item.CostoUnitario,
                    Subtotal = item.CostoUnitario * item.Cantidad
                });

                producto.StockActual += item.Cantidad;
                producto.CostoCompra = item.CostoUnitario; // Actualiza el costo de compra al último registrado
            }

            compra.Total = compra.Detalles.Sum(d => d.Subtotal);

            _db.Compras.Add(compra);
            await _db.SaveChangesAsync();   // aquí se genera compra.Id

            // 7. Un movimiento de inventario por cada producto
            foreach (var item in items)
            {
                var producto = productos[item.ProductoId];

                _db.MovimientosInventario.Add(new MovimientoInventario
                {
                    Producto = producto,
                    Tipo = TipoMovimiento.Compra,
                    Cantidad = item.Cantidad,
                    StockResultante = producto.StockActual,
                    CompraId = compra.Id,
                    UsuarioId = usuarioId,
                    Fecha = compra.Fecha
                });
            }

            await _db.SaveChangesAsync();

            await transaccion.CommitAsync();
            return ResultadoCompra.Ok(compra.Id, compra.Numero, compra.Total);
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.InnerException is DbUpdateException)
        {
            // Dos operaciones simultáneas chocaron (número repetido o bloqueo).
            // Al salir del método, "await using" deshace la transacción
            return ResultadoCompra.Fallo(
                "No se pudo guardar la compra porque otra operación modificó los datos al mismo tiempo. Inténtalo de nuevo.");
        }
    }

    // ==========================================
    // HISTORIAL
    // ==========================================
    public async Task<List<CompraListadoDto>> ListarAsync()
    {
        var compras = await _db.Compras
            .AsNoTracking()
            .OrderByDescending(c => c.Numero)
            .Take(100)
            .Select(c => new
            {
                c.Id,
                c.Numero,
                c.Fecha,
                c.Total,
                c.NombreSuplidor,
                c.UsuarioId,
                Articulos = c.Detalles.Sum(d => d.Cantidad)
            })
            .ToListAsync();

        var nombres = await NombresDeUsuariosAsync(
            compras.Select(c => c.UsuarioId).Distinct().ToList());

        return compras.Select(c => new CompraListadoDto
        {
            Id = c.Id,
            Numero = c.Numero,
            Fecha = c.Fecha,
            Total = c.Total,
            Articulos = c.Articulos,
            Suplidor = c.NombreSuplidor ?? "—",
            RegistradaPor = nombres.GetValueOrDefault(c.UsuarioId, "—")
        }).ToList();
    }

    // ==========================================
    // DETALLE
    // ==========================================
    public async Task<CompraDetalleDto?> ObtenerAsync(int id)
    {
        var compra = await _db.Compras
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new
            {
                c.Id,
                c.Numero,
                c.Fecha,
                c.Total,
                c.NombreSuplidor,
                c.UsuarioId,
                Lineas = c.Detalles.Select(d => new LineaCompraDto
                {
                    Producto = d.Producto.Nombre,
                    Codigo = d.Producto.Codigo,
                    Cantidad = d.Cantidad,
                    CostoUnitario = d.CostoUnitario,
                    Subtotal = d.Subtotal
                }).ToList()
            })
            .FirstOrDefaultAsync();

        if (compra == null)
        {
            return null;
        }

        var nombres = await NombresDeUsuariosAsync(new List<string> { compra.UsuarioId });

        return new CompraDetalleDto
        {
            Id = compra.Id,
            Numero = compra.Numero,
            Fecha = compra.Fecha,
            Total = compra.Total,
            Suplidor = compra.NombreSuplidor ?? "—",
            RegistradaPor = nombres.GetValueOrDefault(compra.UsuarioId, "—"),
            Lineas = compra.Lineas
        };
    }

    private async Task<Dictionary<string, string>> NombresDeUsuariosAsync(List<string> ids)
    {
        return await _db.Users
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre);
    }
}