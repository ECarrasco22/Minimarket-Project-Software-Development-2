using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

public class AnalisisService : IAnalisisService
{
    private const int MaximoEnLista = 20;

    // Con más días que esto, el gráfico agrupa por mes
    private const int MaximoDeDias = 31;

    // República Dominicana es UTC-4 todo el año
    private const int HorasUtc = -4;

    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-DO");

    private readonly AppDbContext _db;

    public AnalisisService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<AnalisisDto> ObtenerAsync(DateOnly desde, DateOnly hasta, OrdenProductos orden)
    {
        // El período va desde el inicio del primer día hasta antes de que empiece el día siguiente al último
        var inicio = InicioEnUtc(desde);
        var fin = InicioEnUtc(hasta.AddDays(1));
        var inicioAnterior = inicio - (fin - inicio);

        var analisis = new AnalisisDto
        {
            TotalAnterior = await VentasEntre(inicioAnterior, inicio).SumAsync(v => v.Total)
        };

        await LlenarGraficosAsync(analisis, desde, hasta, inicio, fin);
        await LlenarProductosAsync(analisis, inicio, fin, orden);
        await LlenarSinMovimientoAsync(analisis, inicio, fin);

        return analisis;
    }

    private static DateTime InicioEnUtc(DateOnly dia) => dia.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-HorasUtc);

    // Todo el análisis parte de aquí, para que ninguna parte olvide excluir las anuladas
    private IQueryable<Venta> VentasEntre(DateTime inicio, DateTime fin)
        => _db.Ventas.Where(v => v.Fecha >= inicio && v.Fecha < fin && v.FechaAnulacion == null);

    // ==========================================
    // VENTAS POR FECHA Y POR HORA
    // ==========================================
    private async Task LlenarGraficosAsync(
        AnalisisDto analisis, DateOnly desde, DateOnly hasta, DateTime inicio, DateTime fin)
    {
        // SQL Server suma por día y hora. Una sola consulta sirve para los dos gráficos
        var grupos = await VentasEntre(inicio, fin)
            .Select(v => new { Local = v.Fecha.AddHours(HorasUtc), v.Total })
            .GroupBy(v => new { Dia = v.Local.Date, v.Local.Hour })
            .Select(g => new { g.Key.Dia, g.Key.Hour, Total = g.Sum(v => v.Total), Ventas = g.Count() })
            .ToListAsync();

        analisis.Ventas = grupos.Sum(g => g.Ventas);
        analisis.Total = grupos.Sum(g => g.Total);

        PuntoDto Punto(string etiqueta, Func<DateOnly, int, bool> entra)
        {
            var suyos = grupos.Where(g => entra(DateOnly.FromDateTime(g.Dia), g.Hour)).ToList();

            return new PuntoDto
            {
                Etiqueta = etiqueta,
                Total = suyos.Sum(g => g.Total),
                Ventas = suyos.Sum(g => g.Ventas)
            };
        }

        // Se recorren los días, no los grupos: un día sin ventas también debe verse
        if (hasta.DayNumber - desde.DayNumber < MaximoDeDias)
        {
            for (var dia = desde; dia <= hasta; dia = dia.AddDays(1))
            {
                var actual = dia;
                analisis.PorFecha.Add(Punto(actual.ToString("dd/MM", CultureInfo.InvariantCulture), (d, _) => d == actual));
            }
        }
        else
        {
            for (var mes = new DateOnly(desde.Year, desde.Month, 1); mes <= hasta; mes = mes.AddMonths(1))
            {
                var actual = mes;
                analisis.PorFecha.Add(Punto(
                    actual.ToString("MMM yyyy", Espanol),
                    (d, _) => d.Year == actual.Year && d.Month == actual.Month));
            }
        }

        if (grupos.Count > 0)
        {
            // Solo las horas en que el negocio vende, no las 24
            for (var hora = grupos.Min(g => g.Hour); hora <= grupos.Max(g => g.Hour); hora++)
            {
                var actual = hora;
                analisis.PorHora.Add(Punto(NombreDeHora(actual), (_, h) => h == actual));
            }
        }
    }

    // 0 es "12 AM", 15 es "3 PM"
    private static string NombreDeHora(int hora)
        => $"{(hora % 12 == 0 ? 12 : hora % 12)} {(hora < 12 ? "AM" : "PM")}";

    // ==========================================
    // PRODUCTOS VENDIDOS
    // ==========================================
    private async Task LlenarProductosAsync(
        AnalisisDto analisis, DateTime inicio, DateTime fin, OrdenProductos orden)
    {
        // Ganancia: lo vendido, menos el ITBIS, menos lo que costó.
        // Si falta el costo o el ITBIS no se adivina: esa línea va aparte
        var productos = await VentasEntre(inicio, fin)
            .SelectMany(v => v.Detalles)
            .Select(d => new
            {
                d.ProductoId,
                d.Producto.Nombre,
                d.Cantidad,
                d.Subtotal,
                Ganancia = d.Subtotal - d.Itbis - d.CostoUnitario * d.Cantidad
            })
            .GroupBy(d => new { d.ProductoId, d.Nombre })
            .Select(g => new
            {
                g.Key.Nombre,
                Unidades = g.Sum(d => d.Cantidad),
                Vendido = g.Sum(d => d.Subtotal),
                Ganancia = g.Sum(d => d.Ganancia ?? 0),
                SinDatos = g.Sum(d => d.Ganancia == null ? d.Subtotal : 0),
                LineasConDatos = g.Sum(d => d.Ganancia == null ? 0 : 1)
            })
            .ToListAsync();

        analisis.VendidoSinDatos = productos.Sum(p => p.SinDatos);
        analisis.Ganancia = productos.Any(p => p.LineasConDatos > 0) ? productos.Sum(p => p.Ganancia) : null;

        var lista = productos.Select(p => new ProductoVendidoDto
        {
            Nombre = p.Nombre,
            Unidades = p.Unidades,
            Vendido = p.Vendido,
            Ganancia = p.LineasConDatos > 0 ? p.Ganancia : null
        });

        analisis.Productos = lista
            .OrderByDescending(p => orden switch
            {
                OrdenProductos.Vendido => p.Vendido,
                OrdenProductos.Ganancia => p.Ganancia ?? decimal.MinValue,
                _ => p.Unidades
            })
            .ThenBy(p => p.Nombre)
            .Take(MaximoEnLista)
            .ToList();
    }

    // ==========================================
    // PRODUCTOS SIN MOVIMIENTO
    // ==========================================
    private async Task LlenarSinMovimientoAsync(AnalisisDto analisis, DateTime inicio, DateTime fin)
    {
        var vendidos = VentasEntre(inicio, fin).SelectMany(v => v.Detalles).Select(d => d.ProductoId);

        var parados = await _db.Productos
            .Where(p => p.Activo && p.StockActual > 0 && !vendidos.Contains(p.Id))
            // Tiene que haber estado en la tienda desde antes: uno recién llegado no está parado
            .Where(p => _db.MovimientosInventario.Any(m => m.ProductoId == p.Id && m.Fecha < inicio))
            .Select(p => new ProductoSinMovimientoDto
            {
                Nombre = p.Nombre,
                Stock = p.StockActual,
                Dinero = p.StockActual * p.CostoCompra,
                UltimaVenta = _db.DetallesVenta
                    .Where(d => d.ProductoId == p.Id && d.Venta.FechaAnulacion == null)
                    .Max(d => (DateTime?)d.Venta.Fecha)
            })
            .ToListAsync();

        analisis.CantidadSinMovimiento = parados.Count;
        analisis.DineroParado = parados.Sum(p => p.Dinero);
        analisis.SinMovimiento = parados
            .OrderByDescending(p => p.Dinero)
            .ThenBy(p => p.Nombre)
            .Take(MaximoEnLista)
            .ToList();
    }
}