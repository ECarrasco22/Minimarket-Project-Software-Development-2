using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Web.Helpers;
using MiniMarket.Web.Models;

namespace MiniMarket.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class AnalisisController : Controller
{
    private readonly IAnalisisService _analisis;

    public AnalisisController(IAnalisisService analisis)
    {
        _analisis = analisis;
    }

    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? desde, DateOnly? hasta, OrdenProductos orden)
    {
        // Sin fechas: los últimos 30 días, contando hoy
        var ultimo = hasta ?? DateOnly.FromDateTime(DateTime.UtcNow.AHoraLocal());
        var primero = desde ?? ultimo.AddDays(-29);
        var dias = ultimo.DayNumber - primero.DayNumber + 1;

        if (!ModelState.IsValid || dias < 1 || dias > 366)
        {
            TempData["Error"] = "Revisa las fechas: la primera va antes que la última, y el máximo es un año.";
            return RedirectToAction(nameof(Index));
        }

        return View(new AnalisisViewModel
        {
            Desde = primero,
            Hasta = ultimo,
            Orden = orden,
            Datos = await _analisis.ObtenerAsync(primero, ultimo, orden)
        });
    }
}