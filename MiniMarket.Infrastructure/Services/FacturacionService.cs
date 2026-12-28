using System.Data;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

public class FacturacionService : IFacturacionService
{
    private const int NumeroMaximo = 99_999_999;   // ocho dígitos

    private readonly AppDbContext _db;
    private readonly ICurrentTenant _tenant;

    public FacturacionService(AppDbContext db, ICurrentTenant tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    // Tienda no hereda de EntidadDeTienda, así que el filtro global no la cubre:
    // aquí hay que buscarla por su Id
    private Task<Tienda> TiendaActualAsync()
        => _db.Tiendas.FirstAsync(t => t.Id == _tenant.TiendaId);

    // ==========================================
    // DATOS DE LA TIENDA
    // ==========================================
    public async Task<DatosFiscalesDto> ObtenerDatosAsync()
    {
        var tienda = await TiendaActualAsync();
        var hoy = DocumentoFiscal.Hoy();

        return new DatosFiscalesDto
        {
            Nombre = tienda.Nombre,
            Rnc = tienda.Rnc,
            Direccion = tienda.Direccion,
            Telefono = tienda.Telefono,
            Secuencias = await _db.SecuenciasComprobantes
                .AsNoTracking()
                .Select(s => new SecuenciaDto
                {
                    Tipo = s.Tipo,
                    Desde = s.Desde,
                    Hasta = s.Hasta,
                    Siguiente = s.Siguiente,
                    Vence = s.Vence,
                    Vencida = s.Vence != null && s.Vence < hoy
                })
                .ToListAsync()
        };
    }

    public async Task<ResultadoOperacion> GuardarDatosAsync(string? rnc, string? direccion, string? telefono)
    {
        var limpio = DocumentoFiscal.Limpiar(rnc);
        direccion = direccion?.Trim();
        telefono = telefono?.Trim();

        if (limpio == null)
        {
            return ResultadoOperacion.Fallo("El RNC debe tener 9 dígitos, o 11 si es una cédula.");
        }

        if (string.IsNullOrEmpty(direccion) || direccion.Length > 200)
        {
            return ResultadoOperacion.Fallo("Escribe la dirección, con 200 caracteres como máximo.");
        }

        if (telefono?.Length > 30)
        {
            return ResultadoOperacion.Fallo("El teléfono no puede superar los 30 caracteres.");
        }

        var tienda = await TiendaActualAsync();
        tienda.Rnc = limpio;
        tienda.Direccion = direccion;
        tienda.Telefono = string.IsNullOrEmpty(telefono) ? null : telefono;

        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok();
    }

    // ==========================================
    // SECUENCIAS DE COMPROBANTES
    // ==========================================
    public async Task<ResultadoOperacion> RegistrarSecuenciaAsync(RegistrarSecuenciaDto datos)
    {
        var conVencimiento = datos.Tipo == TipoComprobante.CreditoFiscal;

        if (!Enum.IsDefined(datos.Tipo))
        {
            return ResultadoOperacion.Fallo("Elige un tipo de comprobante válido.");
        }

        if (datos.Desde < 1 || datos.Hasta < datos.Desde || datos.Hasta > NumeroMaximo)
        {
            return ResultadoOperacion.Fallo("Revisa el rango: el último número no puede ser menor que el primero.");
        }

        if (conVencimiento && (datos.Vence == null || datos.Vence < DocumentoFiscal.Hoy()))
        {
            return ResultadoOperacion.Fallo("Escribe hasta cuándo es válida la secuencia. No puede ser una fecha pasada.");
        }

        if ((await TiendaActualAsync()).Rnc == null)
        {
            return ResultadoOperacion.Fallo("Guarda primero el RNC de la tienda.");
        }

        // Serializable: nadie puede vender con la secuencia vieja mientras se cambia
        await using var transaccion = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : await _db.Database.BeginTransactionAsync();

        try
        {
            // Todos los NCF miden lo mismo, así que el mayor como texto es el último usado
            var ultimo = await _db.Ventas
                .Where(v => v.TipoComprobante == datos.Tipo)
                .MaxAsync(v => v.Ncf);

            if (ultimo != null && string.CompareOrdinal(datos.Tipo.FormarNcf(datos.Desde), ultimo) <= 0)
            {
                return ResultadoOperacion.Fallo($"El último comprobante usado es {ultimo}. Empieza en uno mayor.");
            }

            var secuencia = await _db.SecuenciasComprobantes.FirstOrDefaultAsync(s => s.Tipo == datos.Tipo);

            if (secuencia == null)
            {
                secuencia = new SecuenciaComprobante { Tipo = datos.Tipo };
                _db.SecuenciasComprobantes.Add(secuencia);
            }

            secuencia.Desde = datos.Desde;
            secuencia.Hasta = datos.Hasta;
            secuencia.Siguiente = datos.Desde;
            secuencia.Vence = conVencimiento ? datos.Vence : null;

            await _db.SaveChangesAsync();
            await transaccion.CommitAsync();

            return ResultadoOperacion.Ok(secuencia.Id);
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.InnerException is DbUpdateException)
        {
            return ResultadoOperacion.Fallo(
                "No se pudo guardar la secuencia porque se estaba usando en ese momento. Inténtalo de nuevo.");
        }
    }

    // ==========================================
    // RESUMEN DE VENTAS DE UN DÍA
    // ==========================================
    public async Task<ResumenDiaDto> ResumenDelDiaAsync(DateTime inicioDelDiaUtc)
    {
        var fin = inicioDelDiaUtc.AddDays(1);

        var ventas = await _db.Ventas
            .AsNoTracking()
            .Include(v => v.Detalles)
            .Where(v => v.Fecha >= inicioDelDiaUtc && v.Fecha < fin)
            .ToListAsync();

        var validas = ventas.Where(v => v.FechaAnulacion == null).ToList();

        return new ResumenDiaDto
        {
            Ventas = validas.Count,
            Total = validas.Sum(v => v.Total),
            Anuladas = ventas.Count - validas.Count,

            Pagos = validas
                .GroupBy(v => v.FormaPago)
                .OrderBy(g => g.Key)
                .Select(g => new ResumenPagoDto
                {
                    FormaPago = g.Key,
                    Ventas = g.Count(),
                    Total = g.Sum(v => v.Total)
                })
                .ToList(),

            Itbis = validas
                .SelectMany(v => v.Detalles)
                .GroupBy(d => d.PorcentajeItbis)
                .OrderByDescending(g => g.Key)
                .Select(g => new ResumenItbisDto
                {
                    Porcentaje = g.Key,
                    Base = g.Sum(d => d.Subtotal - (d.Itbis ?? 0)),
                    Itbis = g.Sum(d => d.Itbis ?? 0)
                })
                .ToList(),

            // Aquí sí entran las anuladas: su número ya se gastó
            Comprobantes = ventas
                .Where(v => v.TipoComprobante != null)
                .GroupBy(v => v.TipoComprobante!.Value)
                .OrderBy(g => g.Key)
                .Select(g => new ResumenComprobanteDto
                {
                    Tipo = g.Key,
                    Primero = g.Min(v => v.Ncf)!,
                    Ultimo = g.Max(v => v.Ncf)!,
                    Emitidos = g.Count(),
                    Anulados = g.Where(v => v.FechaAnulacion != null).Select(v => v.Ncf!).Order().ToList(),
                    Total = g.Where(v => v.FechaAnulacion == null).Sum(v => v.Total)
                })
                .ToList()
        };
    }
}