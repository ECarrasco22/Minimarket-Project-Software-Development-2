using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

public class CajaService : ICajaService
{
    private const string Choque =
        "No se pudo guardar porque otra operación usó la caja al mismo tiempo. Inténtalo de nuevo.";

    private readonly AppDbContext _db;

    public CajaService(AppDbContext db)
    {
        _db = db;
    }

    private Task<IDbContextTransaction> IniciarTransaccionAsync()
        => _db.Database.IsRelational()
            ? _db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : _db.Database.BeginTransactionAsync();

    // ==========================================
    // CONSULTAR
    // ==========================================
    public async Task<CajaDto?> ObtenerAbiertaAsync()
        => await CompletarAsync(_db.Cajas.Where(c => c.FechaCierre == null));

    public async Task<CajaDto?> ObtenerAsync(int id)
        => await CompletarAsync(_db.Cajas.Where(c => c.Id == id));

    public async Task<List<CajaDto>> ListarCerradasAsync(int limite = 100)
    {
        var cajas = await _db.Cajas
            .AsNoTracking()
            .Where(c => c.FechaCierre != null)
            .OrderByDescending(c => c.Id)
            .Take(limite)
            .Select(c => new { Caja = c, Movido = c.Movimientos.Sum(m => m.Monto) })
            .ToListAsync();

        var nombres = await NombresAsync(
            cajas.SelectMany(c => new[] { c.Caja.UsuarioAperturaId, c.Caja.UsuarioCierreId }));

        return cajas.Select(c => ADto(c.Caja, c.Movido, nombres)).ToList();
    }

    // Una caja con todos sus movimientos
    private async Task<CajaDto?> CompletarAsync(IQueryable<Caja> consulta)
    {
        var caja = await consulta
            .AsNoTracking()
            .Include(c => c.Movimientos)
            .FirstOrDefaultAsync();

        if (caja == null)
        {
            return null;
        }

        var nombres = await NombresAsync(caja.Movimientos
            .Select(m => (string?)m.UsuarioId)
            .Append(caja.UsuarioAperturaId)
            .Append(caja.UsuarioCierreId));

        var dto = ADto(caja, caja.Movimientos.Sum(m => m.Monto), nombres);

        dto.Movimientos = caja.Movimientos
            .OrderBy(m => m.Id)
            .Select(m => new MovimientoCajaDto
            {
                Fecha = m.Fecha,
                Tipo = m.Tipo,
                Concepto = m.Concepto,
                Monto = m.Monto,
                Usuario = nombres.GetValueOrDefault(m.UsuarioId, "—")
            })
            .ToList();

        return dto;
    }

    private static CajaDto ADto(Caja caja, decimal movido, Dictionary<string, string> nombres) => new()
    {
        Id = caja.Id,
        FechaApertura = caja.FechaApertura,
        AbiertaPor = nombres.GetValueOrDefault(caja.UsuarioAperturaId, "—"),
        MontoInicial = caja.MontoInicial,
        FechaCierre = caja.FechaCierre,
        CerradaPor = caja.UsuarioCierreId == null ? null : nombres.GetValueOrDefault(caja.UsuarioCierreId, "—"),
        MontoContado = caja.MontoContado,
        Nota = caja.Nota,
        Esperado = caja.MontoInicial + movido
    };

    private async Task<Dictionary<string, string>> NombresAsync(IEnumerable<string?> usuarios)
    {
        var ids = usuarios.Where(id => id != null).Distinct().ToList();

        return await _db.Users
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre);
    }

    // ==========================================
    // ABRIR
    // ==========================================
    public async Task<ResultadoOperacion> AbrirAsync(decimal montoInicial, string usuarioId)
    {
        var error = RevisarMonto(montoInicial, aceptaCero: true);

        if (error != null)
        {
            return ResultadoOperacion.Fallo(error);
        }

        await using var transaccion = await IniciarTransaccionAsync();

        try
        {
            if (await _db.BuscarCajaAbiertaAsync() != null)
            {
                return ResultadoOperacion.Fallo("Ya hay una caja abierta. Ciérrala antes de abrir otra.");
            }

            var caja = new Caja
            {
                MontoInicial = montoInicial,
                UsuarioAperturaId = usuarioId,
                FechaApertura = DateTime.UtcNow
            };

            _db.Cajas.Add(caja);
            await _db.SaveChangesAsync();
            await transaccion.CommitAsync();

            return ResultadoOperacion.Ok(caja.Id);
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.InnerException is DbUpdateException)
        {
            return ResultadoOperacion.Fallo(Choque);
        }
    }

    // ==========================================
    // ENTRADAS Y SALIDAS A MANO
    // ==========================================
    public async Task<ResultadoOperacion> RegistrarMovimientoAsync(
        bool esEntrada, decimal monto, string? motivo, string usuarioId)
    {
        var error = RevisarMonto(monto, aceptaCero: false);
        motivo = motivo?.Trim();

        if (error == null && string.IsNullOrEmpty(motivo))
        {
            error = "Escribe el motivo.";
        }
        else if (error == null && motivo!.Length > 250)
        {
            error = "El motivo no puede superar los 250 caracteres.";
        }

        if (error != null)
        {
            return ResultadoOperacion.Fallo(error);
        }

        await using var transaccion = await IniciarTransaccionAsync();

        try
        {
            var caja = await _db.BuscarCajaAbiertaAsync();

            if (caja == null)
            {
                return ResultadoOperacion.Fallo("La caja está cerrada. Ábrela primero.");
            }

            _db.MoverEfectivo(
                caja,
                esEntrada ? TipoMovimientoCaja.Entrada : TipoMovimientoCaja.Salida,
                esEntrada ? monto : -monto,
                motivo!,
                usuarioId);

            await _db.SaveChangesAsync();
            await transaccion.CommitAsync();

            return ResultadoOperacion.Ok(caja.Id);
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.InnerException is DbUpdateException)
        {
            return ResultadoOperacion.Fallo(Choque);
        }
    }

    // ==========================================
    // CERRAR
    // ==========================================
    public async Task<ResultadoOperacion> CerrarAsync(decimal contado, string? nota, string usuarioId)
    {
        var error = RevisarMonto(contado, aceptaCero: true);
        nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();

        if (error == null && nota?.Length > 250)
        {
            error = "La nota no puede superar los 250 caracteres.";
        }

        if (error != null)
        {
            return ResultadoOperacion.Fallo(error);
        }

        await using var transaccion = await IniciarTransaccionAsync();

        try
        {
            var caja = await _db.BuscarCajaAbiertaAsync();

            if (caja == null)
            {
                return ResultadoOperacion.Fallo("La caja ya estaba cerrada.");
            }

            // La diferencia no se guarda: sale de lo contado menos los movimientos,
            // y en una caja cerrada los movimientos ya no cambian
            caja.FechaCierre = DateTime.UtcNow;
            caja.UsuarioCierreId = usuarioId;
            caja.MontoContado = contado;
            caja.Nota = nota;

            await _db.SaveChangesAsync();
            await transaccion.CommitAsync();

            return ResultadoOperacion.Ok(caja.Id);
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.InnerException is DbUpdateException)
        {
            return ResultadoOperacion.Fallo(Choque);
        }
    }

    // Devuelve el mensaje de error, o null si el monto está bien
    private static string? RevisarMonto(decimal monto, bool aceptaCero)
    {
        if (monto < 0 || (monto == 0 && !aceptaCero))
        {
            return aceptaCero ? "El monto no puede ser negativo." : "El monto debe ser mayor que 0.";
        }

        return monto == Math.Round(monto, 2) ? null : "El monto solo puede tener dos decimales.";
    }
}