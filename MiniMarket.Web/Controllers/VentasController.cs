using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Web.Models;

namespace MiniMarket.Web.Controllers;

[Authorize]
public class VentasController : Controller
{
    private readonly IVentaService _ventas;
    private readonly IProductoService _productos;
    private readonly ICajaService _caja;
    private readonly IFacturacionService _facturacion;

    public VentasController(
        IVentaService ventas, IProductoService productos, ICajaService caja, IFacturacionService facturacion)
    {
        _facturacion = facturacion;
        _caja = caja;
        _ventas = ventas;
        _productos = productos;
    }

    private string UsuarioActualId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    // Admin: null (ve todas). Caja: su propio Id (ve solo las suyas)
    private string? FiltroUsuario =>
        User.IsInRole(Roles.Admin) ? null : UsuarioActualId;

    // ==========================================
    // HISTORIAL
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var lista = await _ventas.ListarAsync(FiltroUsuario);

        // El servicio trae las 100 más recientes; aquí se muestran de menor a mayor
        return View(lista.OrderBy(v => v.Numero).ToList());
    }

    // ==========================================
    // PANTALLA DE NUEVA VENTA
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Nueva()
    {
        // Para avisar antes de llenar el carrito, y no al momento de cobrar
        ViewData["CajaCerrada"] = await _caja.ObtenerAbiertaAsync() == null;

        // La vista necesita saber qué comprobantes quedan
        return View(await _facturacion.ObtenerDatosAsync());
    }

    // El buscador del carrito. Usa ProductoDto, que NO tiene costo
    [HttpGet]
    public async Task<IActionResult> BuscarProductos(string? q)
    {
        var lista = await _productos.ListarAsync(q, null, soloActivos: true, limite: 20);

        return Json(lista.Select(p => new
        {
            p.Id,
            p.Codigo,
            p.Nombre,
            p.PrecioVenta,
            p.StockActual,
            p.StockBajo
        }));
    }

    // ==========================================
    // CONFIRMAR (lo llama el JavaScript)
    // ==========================================
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirmar([FromBody] ConfirmarVentaDto? datos)
    {
        // null: lo que llegó no se pudo leer (por ejemplo, una forma de pago que no existe)
        if (datos == null)
        {
            return Json(new { ok = false, errores = new[] { "Los datos de la venta no son válidos. Recarga la página." } });
        }

        var resultado = await _ventas.ConfirmarAsync(datos, UsuarioActualId);

        if (!resultado.Exitoso)
        {
            return Json(new { ok = false, errores = resultado.Errores });
        }

        return Json(new
        {
            ok = true,
            ventaId = resultado.VentaId,
            numero = resultado.Numero,
            total = resultado.Total,
            devuelta = resultado.Devuelta,
            ncf = resultado.Ncf,
            facturaUrl = Url.Action(nameof(Factura), new { id = resultado.VentaId })
        });
    }

    // ==========================================
    // DETALLE (se carga dentro de una ventana modal)
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Detalle(int id)
    {
        var venta = await _ventas.ObtenerAsync(id, FiltroUsuario);

        if (venta == null)
        {
            return NotFound();
        }

        return PartialView("_Detalle", venta);
    }

    // ==========================================
    // FACTURA PARA IMPRIMIR
    // ==========================================
    [HttpGet]
    public async Task<IActionResult> Factura(int id)
    {
        var venta = await _ventas.ObtenerAsync(id, FiltroUsuario);

        if (venta == null)
        {
            return NotFound();
        }

        return View(new FacturaViewModel
        {
            Venta = venta,
            Tienda = await _facturacion.ObtenerDatosAsync()
        });
    }

    // ==========================================
    // ANULAR (solo Admin)
    // ==========================================
    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Anular(int id, string? motivo)
    {
        var resultado = await _ventas.AnularAsync(id, motivo, UsuarioActualId);

        if (resultado.Exitoso)
        {
            TempData["Exito"] = "Venta anulada. Los productos regresaron al inventario.";
        }
        else
        {
            TempData["Error"] = string.Join(" ", resultado.Errores);
        }

        return RedirectToAction(nameof(Index));
    }
}