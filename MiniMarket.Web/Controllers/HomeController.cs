using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Web.Helpers;
using MiniMarket.Web.Models;

namespace MiniMarket.Web.Controllers
{
    public class HomeController : Controller
    {
        private readonly IPanelService _panel;
        private readonly IVentaService _ventas;
        private readonly IProductoService _productos;

        public HomeController(IPanelService panel, IVentaService ventas, IProductoService productos)
        {
            _panel = panel;
            _ventas = ventas;
            _productos = productos;
        }

        // ==========================================
        // PANEL DE RESUMEN
        // ==========================================
        public async Task<IActionResult> Index()
        {
            // Admin: null (toda la tienda). Caja: su propio Id (solo sus ventas)
            var filtroUsuario = User.IsInRole(Roles.Admin)
                ? null
                : User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

            var model = new PanelViewModel
            {
                Resumen = await _panel.ObtenerAsync(filtroUsuario, FechaExtensions.InicioDeHoyUtc()),
                StockBajo = await _productos.ListarAsync(
                    null, null, soloActivos: true, limite: 5, soloStockBajo: true),
                UltimasVentas = await _ventas.ListarAsync(filtroUsuario, limite: 5)
            };

            return View(model);
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}