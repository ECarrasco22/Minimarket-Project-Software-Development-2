using System.Data;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

public class InventarioService : IInventarioService
{
    private readonly AppDbContext _db;

    public InventarioService(AppDbContext db)
    {
        _db = db;
    }

    // ==========================================
    // AJUSTE MANUAL
    // ==========================================
    public async Task<ResultadoOperacion> AjustarAsync(AjusteInventarioDto datos, string usuarioId)
    {
        // 1. Validaciones básicas (no necesitan la base de datos)
        if (datos.Cantidad <= 0)
        {
            return ResultadoOperacion.Fallo("La cantidad debe ser mayor que 0.");
        }

        if (string.IsNullOrWhiteSpace(datos.Motivo))
        {
            return ResultadoOperacion.Fallo("El motivo es obligatorio.");
        }

        var motivo = datos.Motivo.Trim();

        if (motivo.Length > 250)
        {
            return ResultadoOperacion.Fallo("El motivo no puede superar los 250 caracteres.");
        }

        // 2. Transacción (igual que en Ventas y Compras)
        await using var transaccion = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : await _db.Database.BeginTransactionAsync();

        try
        {
            // 3. El producto debe ser de esta tienda (filtro global) y estar activo
            var producto = await _db.Productos
                .FirstOrDefaultAsync(p => p.Id == datos.ProductoId);

            if (producto == null)
            {
                return ResultadoOperacion.Fallo("Producto no encontrado.");
            }

            if (!producto.Activo)
            {
                return ResultadoOperacion.Fallo(
                    $"El producto \"{producto.Nombre}\" está inactivo. Actívalo antes de ajustarlo.");
            }

            // 4. Aquí se decide el signo: positivo entra, negativo sale
            var cambio = datos.EsEntrada ? datos.Cantidad : -datos.Cantidad;

            if (producto.StockActual + cambio < 0)
            {
                return ResultadoOperacion.Fallo(
                    $"No puedes sacar {datos.Cantidad}. Stock disponible: {producto.StockActual}.");
            }

            // 5. Cambiar el stock y dejar el rastro, en el mismo guardado
            producto.StockActual += cambio;

            _db.MovimientosInventario.Add(new MovimientoInventario
            {
                Producto = producto,
                Tipo = TipoMovimiento.Ajuste,
                Cantidad = cambio,
                StockResultante = producto.StockActual,
                Motivo = motivo,
                UsuarioId = usuarioId,
                Fecha = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
            await transaccion.CommitAsync();

            return ResultadoOperacion.Ok();
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.InnerException is DbUpdateException)
        {
            // Otra venta, compra o ajuste tocó el producto en el mismo instante.
            // Al salir del método, "await using" deshace la transacción
            return ResultadoOperacion.Fallo(
                "No se pudo guardar el ajuste porque otra operación modificó los datos al mismo tiempo. Inténtalo de nuevo.");
        }
    }

    // ==========================================
    // HISTORIAL DE MOVIMIENTOS
    // ==========================================
    public async Task<List<MovimientoListadoDto>> ListarMovimientosAsync(int? productoId)
    {
        var consulta = _db.MovimientosInventario.AsNoTracking();

        if (productoId.HasValue)
        {
            consulta = consulta.Where(m => m.ProductoId == productoId.Value);
        }

        var movimientos = await consulta
            .OrderByDescending(m => m.Id)
            .Take(100)
            .Select(m => new
            {
                m.Fecha,
                Producto = m.Producto.Nombre,
                m.Tipo,
                m.Cantidad,
                m.StockResultante,
                m.Motivo,
                m.UsuarioId
            })
            .ToListAsync();

        var ids = movimientos.Select(m => m.UsuarioId).Distinct().ToList();

        var nombres = await _db.Users
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre);

        return movimientos.Select(m => new MovimientoListadoDto
        {
            Fecha = m.Fecha,
            Producto = m.Producto,
            Tipo = m.Tipo == TipoMovimiento.Anulacion ? "Anulación" : m.Tipo.ToString(),
            Cantidad = m.Cantidad,
            StockResultante = m.StockResultante,
            Motivo = m.Motivo,
            Usuario = nombres.GetValueOrDefault(m.UsuarioId, "—")
        }).ToList();
    }
}