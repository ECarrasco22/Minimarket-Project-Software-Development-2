using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Web.Helpers;

namespace MiniMarket.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class FacturacionController : Controller
{
    private readonly IFacturacionService _facturacion;

    public FacturacionController(IFacturacionService facturacion)
    {
        _facturacion = facturacion;
    }

    private IActionResult Volver(ResultadoOperacion resultado, string exito)
    {
        TempData[resultado.Exitoso ? "Exito" : "Error"] =
            resultado.Exitoso ? exito : string.Join(" ", resultado.Errores);

        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // DATOS Y SECUENCIAS
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Index()
        => View(await _facturacion.ObtenerDatosAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GuardarDatos(string? rnc, string? direccion, string? telefono)
        => Volver(await _facturacion.GuardarDatosAsync(rnc, direccion, telefono), "Datos de la tienda guardados.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegistrarSecuencia(RegistrarSecuenciaDto datos)
        => Volver(await _facturacion.RegistrarSecuenciaAsync(datos), "Secuencia registrada.");

    // ==========================================
    // RESUMEN DEL DÍA
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Resumen(DateOnly? fecha)
    {
        var dia = fecha ?? DateOnly.FromDateTime(DateTime.UtcNow.AHoraLocal());
        ViewData["Fecha"] = dia;

        return View(await _facturacion.ResumenDelDiaAsync(dia.InicioEnUtc()));
    }
}