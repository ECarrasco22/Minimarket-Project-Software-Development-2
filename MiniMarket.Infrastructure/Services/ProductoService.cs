using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

public class ProductoService : IProductoService
{
    private readonly AppDbContext _db;

    public ProductoService(AppDbContext db)
    {
        _db = db;
    }

    // ==========================================
    // AYUDAS
    // ==========================================

    // Convierte "" o "   " en null. Importante para el índice único del código
    private static string? LimpiarTexto(string? texto)
        => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private IQueryable<Producto> Filtrar(string? busqueda, int? categoriaId)
    {
        var consulta = _db.Productos.AsNoTracking();

        if (categoriaId.HasValue)
        {
            consulta = consulta.Where(p => p.CategoriaId == categoriaId.Value);
        }

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var texto = busqueda.Trim();
            consulta = consulta.Where(p =>
                p.Nombre.Contains(texto) ||
                (p.Codigo != null && p.Codigo.Contains(texto)));
        }

        return consulta;
    }

    private async Task<string?> ValidarAsync(ProductoGuardarDto d, int? idActual)
    {
        if (string.IsNullOrWhiteSpace(d.Nombre))
            return "El nombre es obligatorio.";
        if (d.PrecioVenta <= 0)
            return "El precio de venta debe ser mayor que 0.";
        if (d.CostoCompra <= 0)
            return "El costo de compra debe ser mayor que 0.";
        if (!Enum.IsDefined(d.TasaItbis))
            return "Elige una tasa de ITBIS válida.";
        if (d.StockInicial < 0)
            return "El stock inicial no puede ser negativo.";
        if (d.StockMinimo < 0)
            return "El stock mínimo no puede ser negativo.";

        var codigo = LimpiarTexto(d.Codigo);
        var excluir = idActual ?? 0;

        if (codigo != null &&
            await _db.Productos.AnyAsync(p => p.Codigo == codigo && p.Id != excluir))
        {
            return "Ya existe un producto con ese código.";
        }

        // La categoría debe existir EN ESTA TIENDA (el filtro global lo garantiza)
        if (d.CategoriaId.HasValue &&
            !await _db.Categorias.AnyAsync(c => c.Id == d.CategoriaId.Value))
        {
            return "La categoría seleccionada no existe.";
        }

        return null;
    }

    // ==========================================
    // LISTAR SIN COSTO (Caja)
    // ==========================================
    public async Task<List<ProductoDto>> ListarAsync(
 string? busqueda, int? categoriaId, bool soloActivos, int? limite = null,
 bool soloStockBajo = false)
    {
        var consulta = Filtrar(busqueda, categoriaId);

        if (soloActivos)
        {
            consulta = consulta.Where(p => p.Activo);
        }

        if (soloStockBajo)
        {
            // Primero lo más urgente: lo que tiene menos existencias
            consulta = consulta
                .Where(p => p.StockActual <= p.StockMinimo)
                .OrderBy(p => p.StockActual)
                .ThenBy(p => p.Nombre);
        }
        else
        {
            consulta = consulta.OrderBy(p => p.Nombre);
        }

        if (limite.HasValue)
        {
            consulta = consulta.Take(limite.Value);
        }

        return await consulta
            .Select(p => new ProductoDto
            {
                Id = p.Id,
                Codigo = p.Codigo,
                Nombre = p.Nombre,
                Descripcion = p.Descripcion,
                CategoriaNombre = p.Categoria != null ? p.Categoria.Nombre : null,
                PrecioVenta = p.PrecioVenta,
                TasaItbis = p.TasaItbis,
                StockActual = p.StockActual,
                StockMinimo = p.StockMinimo,
                Activo = p.Activo
            })
            .ToListAsync();
    }

    // ==========================================
    // LISTAR CON COSTO (Admin)
    // ==========================================
    public async Task<List<ProductoAdminDto>> ListarAdminAsync(
     string? busqueda, int? categoriaId, bool soloActivos = false, int? limite = null)
    {
        var consulta = Filtrar(busqueda, categoriaId);

        if (soloActivos)
        {
            consulta = consulta.Where(p => p.Activo);
        }

        consulta = consulta.OrderBy(p => p.Nombre);

        if (limite.HasValue)
        {
            consulta = consulta.Take(limite.Value);
        }

        return await consulta
            .Select(p => new ProductoAdminDto
            {
                Id = p.Id,
                Codigo = p.Codigo,
                Nombre = p.Nombre,
                Descripcion = p.Descripcion,
                CategoriaNombre = p.Categoria != null ? p.Categoria.Nombre : null,
                CategoriaId = p.CategoriaId,
                PrecioVenta = p.PrecioVenta,
                TasaItbis = p.TasaItbis,
                CostoCompra = p.CostoCompra,
                StockActual = p.StockActual,
                StockMinimo = p.StockMinimo,
                Activo = p.Activo
            })
            .ToListAsync();
    }

    // ==========================================
    // OBTENER UNO (Admin)
    // ==========================================
    public async Task<ProductoAdminDto?> ObtenerAdminAsync(int id)
    {
        return await _db.Productos
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ProductoAdminDto
            {
                Id = p.Id,
                Codigo = p.Codigo,
                Nombre = p.Nombre,
                Descripcion = p.Descripcion,
                CategoriaNombre = p.Categoria != null ? p.Categoria.Nombre : null,
                CategoriaId = p.CategoriaId,
                PrecioVenta = p.PrecioVenta,
                TasaItbis = p.TasaItbis,
                CostoCompra = p.CostoCompra,
                StockActual = p.StockActual,
                StockMinimo = p.StockMinimo,
                Activo = p.Activo
            })
            .FirstOrDefaultAsync();
    }

    // ==========================================
    // CREAR
    // ==========================================
    public async Task<ResultadoOperacion> CrearAsync(ProductoGuardarDto datos, string usuarioId)
    {
        var error = await ValidarAsync(datos, null);
        if (error != null)
        {
            return ResultadoOperacion.Fallo(error);
        }

        var producto = new Producto
        {
            Codigo = LimpiarTexto(datos.Codigo),
            Nombre = datos.Nombre.Trim(),
            Descripcion = LimpiarTexto(datos.Descripcion),
            PrecioVenta = datos.PrecioVenta,
            TasaItbis = datos.TasaItbis,
            CostoCompra = datos.CostoCompra,
            StockActual = datos.StockInicial,
            StockMinimo = datos.StockMinimo,
            CategoriaId = datos.CategoriaId,
            Activo = true
        };

        _db.Productos.Add(producto);

        // El stock inicial queda registrado como un movimiento de ajuste
        if (datos.StockInicial > 0)
        {
            _db.MovimientosInventario.Add(new MovimientoInventario
            {
                Producto = producto,
                Tipo = TipoMovimiento.Ajuste,
                Cantidad = datos.StockInicial,
                StockResultante = datos.StockInicial,
                Motivo = "Stock inicial",
                UsuarioId = usuarioId,
                Fecha = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok(producto.Id);
    }

    // ==========================================
    // ACTUALIZAR (no toca el stock)
    // ==========================================
    public async Task<ResultadoOperacion> ActualizarAsync(int id, ProductoGuardarDto datos)
    {
        var producto = await _db.Productos.FirstOrDefaultAsync(p => p.Id == id);

        if (producto == null)
        {
            return ResultadoOperacion.Fallo("Producto no encontrado.");
        }

        var error = await ValidarAsync(datos, id);
        if (error != null)
        {
            return ResultadoOperacion.Fallo(error);
        }

        producto.Codigo = LimpiarTexto(datos.Codigo);
        producto.Nombre = datos.Nombre.Trim();
        producto.Descripcion = LimpiarTexto(datos.Descripcion);
        producto.PrecioVenta = datos.PrecioVenta;
        producto.TasaItbis = datos.TasaItbis;
        producto.CostoCompra = datos.CostoCompra;
        producto.StockMinimo = datos.StockMinimo;
        producto.CategoriaId = datos.CategoriaId;

        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok();
    }

    // ==========================================
    // ACTIVAR / DESACTIVAR
    // ==========================================
    public async Task<ResultadoOperacion> CambiarEstadoAsync(int id, bool activo)
    {
        var producto = await _db.Productos.FirstOrDefaultAsync(p => p.Id == id);

        if (producto == null)
        {
            return ResultadoOperacion.Fallo("Producto no encontrado.");
        }

        producto.Activo = activo;
        await _db.SaveChangesAsync();

        return ResultadoOperacion.Ok();
    }
}