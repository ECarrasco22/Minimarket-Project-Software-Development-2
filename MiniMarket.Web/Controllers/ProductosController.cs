using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Web.Models;

namespace MiniMarket.Web.Controllers;

[Authorize]
public class ProductosController : Controller
{
    private readonly IProductoService _productos;
    private readonly ICategoriaService _categorias;

    public ProductosController(IProductoService productos, ICategoriaService categorias)
    {
        _productos = productos;
        _categorias = categorias;
    }

    // ==========================================
    // AYUDAS
    // ==========================================

    // Llena el <select> de categorías. Incluye la categoría actual aunque esté inactiva
    private async Task CargarCategoriasAsync(int? seleccionada)
    {
        var todas = await _categorias.ListarAsync(null, soloActivas: false);
        var visibles = todas.Where(c => c.Activo || c.Id == seleccionada);
        ViewBag.Categorias = new SelectList(visibles, "Id", "Nombre", seleccionada);
    }

    private static ProductoGuardarDto ADto(ProductoViewModel m) => new()
    {
        Codigo = m.Codigo,
        Nombre = m.Nombre,
        Descripcion = m.Descripcion,
        PrecioVenta = m.PrecioVenta,
        TasaItbis = m.TasaItbis,
        CostoCompra = m.CostoCompra,
        StockInicial = m.StockInicial,
        StockMinimo = m.StockMinimo,
        CategoriaId = m.CategoriaId
    };

    // ==========================================
    // LISTA (vista distinta según el rol)
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Index(string? busqueda, int? categoriaId)
    {
        var esAdmin = User.IsInRole(Roles.Admin);

        var categorias = await _categorias.ListarAsync(null, soloActivas: !esAdmin);
        ViewBag.Categorias = new SelectList(categorias, "Id", "Nombre", categoriaId);
        ViewData["Busqueda"] = busqueda;

        if (esAdmin)
        {
            var lista = await _productos.ListarAdminAsync(busqueda, categoriaId);
            return View(lista);
        }

        var listaCaja = await _productos.ListarAsync(busqueda, categoriaId, soloActivos: true);
        return View("IndexCaja", listaCaja);
    }

    // ==========================================
    // CREAR (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Crear()
    {
        await CargarCategoriasAsync(null);
        return View(new ProductoViewModel());
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(ProductoViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await CargarCategoriasAsync(model.CategoriaId);
            return View(model);
        }

        var usuarioId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var resultado = await _productos.CrearAsync(ADto(model), usuarioId);

        if (!resultado.Exitoso)
        {
            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            await CargarCategoriasAsync(model.CategoriaId);
            return View(model);
        }

        TempData["Exito"] = "Producto creado correctamente.";
        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // EDITAR (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        var p = await _productos.ObtenerAdminAsync(id);

        if (p == null)
        {
            return NotFound();
        }

        await CargarCategoriasAsync(p.CategoriaId);

        return View(new ProductoViewModel
        {
            Id = p.Id,
            Codigo = p.Codigo,
            Nombre = p.Nombre,
            Descripcion = p.Descripcion,
            PrecioVenta = p.PrecioVenta,
            TasaItbis =   p.TasaItbis,
            CostoCompra = p.CostoCompra,
            StockMinimo = p.StockMinimo,
            CategoriaId = p.CategoriaId,
            StockActual = p.StockActual
        });
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Editar(ProductoViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await CargarCategoriasAsync(model.CategoriaId);
            return View(model);
        }

        var resultado = await _productos.ActualizarAsync(model.Id, ADto(model));

        if (!resultado.Exitoso)
        {
            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            await CargarCategoriasAsync(model.CategoriaId);
            return View(model);
        }

        TempData["Exito"] = "Producto actualizado correctamente.";
        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // ACTIVAR / DESACTIVAR (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarEstado(int id, bool activo)
    {
        var resultado = await _productos.CambiarEstadoAsync(id, activo);

        if (!resultado.Exitoso)
        {
            TempData["Error"] = string.Join(" ", resultado.Errores);
        }
        else if (activo)
        {
            TempData["Exito"] = "Producto activado.";
        }
        else
        {
            TempData["Error"] = "Producto desactivado.";
        }

        return RedirectToAction(nameof(Index));
    }
}