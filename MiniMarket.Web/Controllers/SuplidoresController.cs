using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Web.Models;

namespace MiniMarket.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class SuplidoresController : Controller
{
    private readonly ISuplidorService _suplidores;

    public SuplidoresController(ISuplidorService suplidores)
    {
        _suplidores = suplidores;
    }

    private static SuplidorGuardarDto ADto(SuplidorViewModel m) => new()
    {
        Nombre = m.Nombre,
        Telefono = m.Telefono,
        Correo = m.Correo
    };

    // ==========================================
    // LISTA
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Index(string? busqueda)
    {
        var lista = await _suplidores.ListarAsync(busqueda, soloActivos: false);

        ViewData["Busqueda"] = busqueda;
        return View(lista);
    }

    // ==========================================
    // CREAR
    // ==========================================
    [HttpGet]
    public IActionResult Crear()
    {
        return View(new SuplidorViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(SuplidorViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var resultado = await _suplidores.CrearAsync(ADto(model));

        if (!resultado.Exitoso)
        {
            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData["Exito"] = "Suplidor creado correctamente.";
        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // EDITAR
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        var s = await _suplidores.ObtenerAsync(id);

        if (s == null)
        {
            return NotFound();
        }

        return View(new SuplidorViewModel
        {
            Id = s.Id,
            Nombre = s.Nombre,
            Telefono = s.Telefono,
            Correo = s.Correo
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Editar(SuplidorViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var resultado = await _suplidores.ActualizarAsync(model.Id, ADto(model));

        if (!resultado.Exitoso)
        {
            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData["Exito"] = "Suplidor actualizado correctamente.";
        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // ACTIVAR / DESACTIVAR
    // ==========================================
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarEstado(int id, bool activo)
    {
        var resultado = await _suplidores.CambiarEstadoAsync(id, activo);

        if (!resultado.Exitoso)
        {
            TempData["Error"] = string.Join(" ", resultado.Errores);
        }
        else if (activo)
        {
            TempData["Exito"] = "Suplidor activado.";
        }
        else
        {
            TempData["Error"] = "Suplidor desactivado.";
        }

        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // ELIMINAR
    // ==========================================
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Eliminar(int id)
    {
        var resultado = await _suplidores.EliminarAsync(id);

        if (resultado.Exitoso)
        {
            TempData["Exito"] = "Suplidor eliminado.";
        }
        else
        {
            TempData["Error"] = string.Join(" ", resultado.Errores);
        }

        return RedirectToAction(nameof(Index));
    }
}