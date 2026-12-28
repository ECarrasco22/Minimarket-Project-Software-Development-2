using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;

namespace MiniMarket.Web.Controllers;

[Authorize]
public class CajaController : Controller
{
    private readonly ICajaService _caja;

    public CajaController(ICajaService caja)
    {
        _caja = caja;
    }

    private string UsuarioActualId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    private IActionResult Volver(ResultadoOperacion resultado, string exito)
    {
        TempData[resultado.Exitoso ? "Exito" : "Error"] =
            resultado.Exitoso ? exito : string.Join(" ", resultado.Errores);

        return RedirectToAction(nameof(Index));
    }

    // decimal? y no decimal: un campo vacío debe dar error, no contarse como 0
    private IActionResult MontoInvalido()
        => Volver(ResultadoOperacion.Fallo("Escribe un monto válido."), string.Empty);

    // ==========================================
    // LA CAJA DE AHORA
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var caja = await _caja.ObtenerAbiertaAsync();

        // El cajero cuenta sin saber cuánto debería haber. El dato ni sale del servidor
        if (caja != null && !User.IsInRole(Roles.Admin))
        {
            caja.Esperado = 0;
            caja.Movimientos.Clear();
        }

        return View(caja);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Abrir(decimal? monto)
    {
        if (monto == null)
        {
            return MontoInvalido();
        }

        return Volver(await _caja.AbrirAsync(monto.Value, UsuarioActualId), "Caja abierta. Ya puedes cobrar en efectivo.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Mover(bool esEntrada, decimal? monto, string? motivo)
    {
        if (monto == null)
        {
            return MontoInvalido();
        }

        return Volver(
            await _caja.RegistrarMovimientoAsync(esEntrada, monto.Value, motivo, UsuarioActualId),
            $"{(esEntrada ? "Entrada" : "Salida")} de RD$ {monto:N2} registrada.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cerrar(decimal? contado, string? nota)
    {
        if (contado == null)
        {
            return MontoInvalido();
        }

        var resultado = await _caja.CerrarAsync(contado.Value, nota, UsuarioActualId);

        if (!resultado.Exitoso)
        {
            return Volver(resultado, string.Empty);
        }

        // Ya cerrada, la diferencia se le dice a quien contó
        var diferencia = (await _caja.ObtenerAsync(resultado.Id!.Value))!.Diferencia!.Value;

        if (diferencia == 0)
        {
            TempData["Exito"] = "Caja cerrada. Cuadró exacta.";
        }
        else
        {
            TempData["Error"] = diferencia > 0
                ? $"Caja cerrada. Sobran RD$ {diferencia:N2}."
                : $"Caja cerrada. Faltan RD$ {-diferencia:N2}.";
        }

        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // HISTORIAL (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Historial()
    {
        var lista = await _caja.ListarCerradasAsync();

        return View(lista.OrderBy(c => c.Id).ToList());
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Detalle(int id)
    {
        var caja = await _caja.ObtenerAsync(id);

        return caja == null ? NotFound() : View(caja);
    }
}