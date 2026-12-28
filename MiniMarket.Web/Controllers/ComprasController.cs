using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using System.Security.Claims;
using static MiniMarket.Application.Models.CompraDto;

namespace MiniMarket.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class ComprasController : Controller
{
    private readonly ICompraService _compras;
    private readonly IProductoService _productos;
    private readonly ISuplidorService _suplidores;

    public ComprasController(
        ICompraService compras,
        IProductoService productos,
        ISuplidorService suplidores)
    {
        _compras = compras;
        _productos = productos;
        _suplidores = suplidores;
    }

    private string UsuarioActualId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    // ==========================================
    // HISTORIAL
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var lista = await _compras.ListarAsync();

        // El servicio trae las 100 más recientes; aquí se muestran de menor a mayor
        return View(lista.OrderBy(c => c.Numero).ToList());
    }

    // ==========================================
    // PANTALLA DE NUEVA COMPRA
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Nueva()
    {
        var suplidores = await _suplidores.ListarAsync(null, soloActivos: true);
        return View(suplidores);
    }

    // Buscador del carrito. Devuelve el costo, por eso la clase es solo para Admin
    [HttpGet]
    public async Task<IActionResult> BuscarProductos(string? q)
    {
        var lista = await _productos.ListarAdminAsync(q, null, soloActivos: true, limite: 20);

        return Json(lista.Select(p => new
        {
            p.Id,
            p.Codigo,
            p.Nombre,
            p.CostoCompra,
            p.StockActual
        }));
    }

    // Producto nuevo desde la ventana emergente. El stock llega con la compra
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearProducto([FromBody] ProductoGuardarDto? datos)
    {
        if (datos == null)
        {
            return Json(new { ok = false, errores = new[] { "Datos no válidos." } });
        }

        datos.StockInicial = 0;

        var resultado = await _productos.CrearAsync(datos, UsuarioActualId);

        if (!resultado.Exitoso)
        {
            return Json(new { ok = false, errores = resultado.Errores });
        }

        return Json(new { ok = true, id = resultado.Id });
    }

    // ==========================================
    // CONFIRMAR (lo llama el JavaScript)
    // ==========================================
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirmar([FromBody] ConfirmarCompraDto? datos)
    {
        var resultado = await _compras.ConfirmarAsync(
            datos ?? new ConfirmarCompraDto(), UsuarioActualId);

        if (!resultado.Exitoso)
        {
            return Json(new { ok = false, errores = resultado.Errores });
        }

        return Json(new
        {
            ok = true,
            compraId = resultado.CompraId,
            numero = resultado.Numero,
            total = resultado.Total
        });
    }

    // ==========================================
    // DETALLE (ventana modal)
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Detalle(int id)
    {
        var compra = await _compras.ObtenerAsync(id);

        if (compra == null)
        {
            return NotFound();
        }

        return PartialView("_Detalle", compra);
    }
}