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
public class InventarioController : Controller
{
    private readonly IInventarioService _inventario;
    private readonly IProductoService _productos;
    private readonly ICategoriaService _categorias;

    public InventarioController(
        IInventarioService inventario, IProductoService productos, ICategoriaService categorias)
    {
        _inventario = inventario;
        _productos = productos;
        _categorias = categorias;
    }

    // ==========================================
    // CONSULTA DE STOCK (Admin y Caja)
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Index(string? busqueda, int? categoriaId, bool soloBajos = false)
    {
        var categorias = await _categorias.ListarAsync(null, soloActivas: true);
        ViewBag.Categorias = new SelectList(categorias, "Id", "Nombre", categoriaId);
        ViewData["Busqueda"] = busqueda;
        ViewData["SoloBajos"] = soloBajos;

        // ProductoDto no tiene costo: esta misma lista sirve para los dos roles
        var lista = await _productos.ListarAsync(
            busqueda, categoriaId, soloActivos: true, soloStockBajo: soloBajos);

        return View(lista);
    }

    // ==========================================
    // AJUSTAR (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Ajustar(int id)
    {
        var producto = await _productos.ObtenerAdminAsync(id);

        if (producto == null)
        {
            return NotFound();
        }

        return View(new AjusteInventarioViewModel
        {
            ProductoId = producto.Id,
            ProductoNombre = producto.Nombre,
            StockActual = producto.StockActual
        });
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ajustar(AjusteInventarioViewModel model)
    {
        var producto = await _productos.ObtenerAdminAsync(model.ProductoId);

        if (producto == null)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            var usuarioId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

            var resultado = await _inventario.AjustarAsync(new AjusteInventarioDto
            {
                ProductoId = model.ProductoId,
                EsEntrada = model.EsEntrada!.Value,
                Cantidad = model.Cantidad!.Value,
                Motivo = model.Motivo
            }, usuarioId);

            if (resultado.Exitoso)
            {
                TempData["Exito"] = $"Stock de \"{producto.Nombre}\" ajustado.";
                return RedirectToAction(nameof(Index));
            }

            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(string.Empty, error);
            }
        }

        // Si algo falló, se repinta el formulario con los datos reales del producto
        model.ProductoNombre = producto.Nombre;
        model.StockActual = producto.StockActual;
        return View(model);
    }

    // ==========================================
    // HISTORIAL DE MOVIMIENTOS (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Movimientos(int? id)
    {
        if (id.HasValue)
        {
            var producto = await _productos.ObtenerAdminAsync(id.Value);

            if (producto == null)
            {
                return NotFound();
            }

            ViewData["Producto"] = producto.Nombre;
        }

        return View(await _inventario.ListarMovimientosAsync(id));
    }
}