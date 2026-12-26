using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Web.Models;

namespace MiniMarket.Web.Controllers;

[Authorize]
public class CategoriasController : Controller
{
    private readonly ICategoriaService _categorias;

    public CategoriasController(ICategoriaService categorias)
    {
        _categorias = categorias;
    }

    // ==========================================
    // LISTA (Admin y Caja)
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Index(string? busqueda)
    {
        var esAdmin = User.IsInRole(Roles.Admin);

        // El Caja solo recibe categorías activas
        var lista = await _categorias.ListarAsync(busqueda, soloActivas: !esAdmin);

        ViewData["Busqueda"] = busqueda;
        return View(lista);
    }

    // ==========================================
    // CREAR (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    public IActionResult Crear()
    {
        return View(new CategoriaViewModel());
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(CategoriaViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var resultado = await _categorias.CrearAsync(model.Nombre);

        if (!resultado.Exitoso)
        {
            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData["Exito"] = "Categoría creada correctamente.";
        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // EDITAR (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        var categoria = await _categorias.ObtenerAsync(id);

        if (categoria == null)
        {
            return NotFound();
        }

        return View(new CategoriaViewModel { Id = categoria.Id, Nombre = categoria.Nombre });
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Editar(CategoriaViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var resultado = await _categorias.ActualizarAsync(model.Id, model.Nombre);

        if (!resultado.Exitoso)
        {
            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData["Exito"] = "Categoría actualizada correctamente.";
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
        var resultado = await _categorias.CambiarEstadoAsync(id, activo);

        if (!resultado.Exitoso)
        {
            TempData["Error"] = string.Join(" ", resultado.Errores);
        }
        else if (activo)
        {
            TempData["Exito"] = "Categoría activada.";
        }
        else
        {
            TempData["Error"] = "Categoría desactivada.";
        }

        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // ELIMINAR (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Eliminar(int id)
    {
        var resultado = await _categorias.EliminarAsync(id);

        if (resultado.Exitoso)
        {
            TempData["Exito"] = "Categoría eliminada.";
        }
        else
        {
            TempData["Error"] = string.Join(" ", resultado.Errores);
        }

        return RedirectToAction(nameof(Index));
    }
}