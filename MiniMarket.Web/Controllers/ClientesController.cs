using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Enums;
using MiniMarket.Web.Models;

namespace MiniMarket.Web.Controllers;

// Caja consulta y registra abonos. Solo el Admin decide a quién se le fía
[Authorize]
public class ClientesController : Controller
{
    private readonly IClienteService _clientes;

    public ClientesController(IClienteService clientes)
    {
        _clientes = clientes;
    }

    private string UsuarioActualId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    private static ClienteGuardarDto ADto(ClienteViewModel m) => new()
    {
        Nombre = m.Nombre,
        Telefono = m.Telefono,
        Documento = m.Documento,
        LimiteCredito = m.LimiteCredito
    };

    // Pasa el resultado al mensaje verde o rojo de la próxima página
    private void Avisar(ResultadoOperacion resultado, string exito)
    {
        if (resultado.Exitoso)
        {
            TempData["Exito"] = exito;
        }
        else
        {
            TempData["Error"] = string.Join(" ", resultado.Errores);
        }
    }

    // ==========================================
    // LISTA
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Index(string? busqueda)
    {
        ViewData["Busqueda"] = busqueda;
        return View(await _clientes.ListarAsync(busqueda, soloActivos: false));
    }

    // La pantalla de venta la pide al elegir "Fiado"
    [HttpGet]
    public async Task<IActionResult> ParaFiar()
    {
        var lista = await _clientes.ListarAsync(null, soloActivos: true);

        return Json(lista.Select(c => new { c.Id, c.Nombre, c.Documento, c.Deuda, c.LimiteCredito }));
    }

    // ==========================================
    // CUENTA Y ABONOS
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Cuenta(int id)
    {
        var cuenta = await _clientes.ObtenerCuentaAsync(id);

        return cuenta == null ? NotFound() : View(cuenta);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Abonar(int id, decimal monto, FormaPago formaPago)
    {
        // Falla si el monto o la forma de pago no se pudieron leer
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Escribe un monto válido.";
            return RedirectToAction(nameof(Cuenta), new { id });
        }

        Avisar(await _clientes.AbonarAsync(id, monto, formaPago, UsuarioActualId),
            $"Abono de RD$ {monto:N2} registrado.");

        return RedirectToAction(nameof(Cuenta), new { id });
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AnularAbono(int id, string? motivo)
    {
        var resultado = await _clientes.AnularAbonoAsync(id, motivo, UsuarioActualId);

        if (resultado.Id == null)
        {
            return NotFound();
        }

        Avisar(resultado, "Abono anulado. La deuda volvió a subir.");
        return RedirectToAction(nameof(Cuenta), new { id = resultado.Id });
    }

    // ==========================================
    // CREAR (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    public IActionResult Crear()
    {
        return View(new ClienteViewModel());
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(ClienteViewModel model)
    {
        if (ModelState.IsValid)
        {
            var resultado = await _clientes.CrearAsync(ADto(model));

            if (resultado.Exitoso)
            {
                TempData["Exito"] = "Cliente creado correctamente.";
                return RedirectToAction(nameof(Index));
            }

            ModelState.AddModelError(string.Empty, string.Join(" ", resultado.Errores));
        }

        return View(model);
    }

    // ==========================================
    // EDITAR (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        var c = await _clientes.ObtenerAsync(id);

        if (c == null)
        {
            return NotFound();
        }

        return View(new ClienteViewModel
        {
            Id = c.Id,
            Nombre = c.Nombre,
            Telefono = c.Telefono,
            Documento = c.Documento,
            LimiteCredito = c.LimiteCredito
        });
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Editar(ClienteViewModel model)
    {
        if (ModelState.IsValid)
        {
            var resultado = await _clientes.ActualizarAsync(model.Id, ADto(model));

            if (resultado.Exitoso)
            {
                TempData["Exito"] = "Cliente actualizado correctamente.";
                return RedirectToAction(nameof(Index));
            }

            ModelState.AddModelError(string.Empty, string.Join(" ", resultado.Errores));
        }

        return View(model);
    }

    // ==========================================
    // ACTIVAR / DESACTIVAR (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarEstado(int id, bool activo)
    {
        Avisar(await _clientes.CambiarEstadoAsync(id, activo),
            activo ? "Cliente activado." : "Cliente desactivado. Ya no se le puede fiar.");

        return RedirectToAction(nameof(Index));
    }
}