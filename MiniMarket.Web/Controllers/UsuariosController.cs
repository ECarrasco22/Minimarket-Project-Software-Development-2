using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Web.Models;

namespace MiniMarket.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class UsuariosController : Controller
{
    private readonly IUsuarioService _usuarios;

    public UsuariosController(IUsuarioService usuarios)
    {
        _usuarios = usuarios;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var lista = await _usuarios.ListarAsync();
        return View(lista);
    }

    [HttpGet]
    public IActionResult Crear()
    {
        return View(new CrearCajeroViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(CrearCajeroViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var dto = new CrearCajeroDto
        {
            Nombre = model.Nombre,
            Correo = model.Correo,
            Password = model.Password
        };

        var resultado = await _usuarios.CrearCajeroAsync(dto);

        if (!resultado.Exitoso)
        {
            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData["Exito"] = "Cajero creado correctamente.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarEstado(string id, bool activo)
    {
        var usuarioActualId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        var resultado = await _usuarios.CambiarEstadoAsync(id, activo, usuarioActualId);

        if (resultado.Exitoso)
        {
            if (activo)
            {
                TempData["Exito"] = "Usuario activado.";
            }
            else
            {
                TempData["Error"] = "Usuario desactivado.";
            }
        }
        else
        {
            TempData["Error"] = string.Join(" ", resultado.Errores);
        }

        return RedirectToAction(nameof(Index));
    }
}