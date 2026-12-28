using System.Data;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

public class ClienteService : IClienteService
{
    private readonly AppDbContext _db;

    public ClienteService(AppDbContext db)
    {
        _db = db;
    }

    // ==========================================
    // LISTAR Y OBTENER
    // ==========================================
    public async Task<List<ClienteDto>> ListarAsync(string? busqueda, bool soloActivos)
    {
        var consulta = _db.Clientes.AsNoTracking();

        if (soloActivos)
        {
            consulta = consulta.Where(c => c.Activo);
        }

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var texto = busqueda.Trim();
            consulta = consulta.Where(c =>
                c.Nombre.Contains(texto) ||
                (c.Telefono != null && c.Telefono.Contains(texto)));
        }

        return await ADto(consulta.OrderBy(c => c.Nombre)).ToListAsync();
    }

    public async Task<ClienteDto?> ObtenerAsync(int id)
    {
        return await ADto(_db.Clientes.AsNoTracking().Where(c => c.Id == id)).FirstOrDefaultAsync();
    }

    // Trae los clientes con su deuda en una sola consulta.
    // Es la misma regla de DeudaExtensions, para muchos clientes a la vez
    private IQueryable<ClienteDto> ADto(IQueryable<Cliente> clientes)
    {
        return clientes.Select(c => new ClienteDto
        {
            Id = c.Id,
            Nombre = c.Nombre,
            Telefono = c.Telefono,
            Documento = c.Documento,
            LimiteCredito = c.LimiteCredito,
            Activo = c.Activo,
            Deuda =
                _db.Ventas
                    .Where(v => v.ClienteId == c.Id
                        && v.FormaPago == FormaPago.Fiado
                        && v.FechaAnulacion == null)
                    .Sum(v => v.Total)
                - _db.Abonos
                    .Where(a => a.ClienteId == c.Id && a.FechaAnulacion == null)
                    .Sum(a => a.Monto)
        });
    }

    // ==========================================
    // CREAR Y ACTUALIZAR
    // ==========================================
    public async Task<ResultadoOperacion> CrearAsync(ClienteGuardarDto datos)
    {
        var cliente = new Cliente();
        var error = await LlenarAsync(cliente, datos);

        if (error != null)
        {
            return ResultadoOperacion.Fallo(error);
        }

        _db.Clientes.Add(cliente);
        await _db.SaveChangesAsync();

        return ResultadoOperacion.Ok(cliente.Id);
    }

    public async Task<ResultadoOperacion> ActualizarAsync(int id, ClienteGuardarDto datos)
    {
        var cliente = await _db.Clientes.FirstOrDefaultAsync(c => c.Id == id);

        if (cliente == null)
        {
            return ResultadoOperacion.Fallo("Cliente no encontrado.");
        }

        var error = await LlenarAsync(cliente, datos);

        if (error != null)
        {
            return ResultadoOperacion.Fallo(error);
        }

        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok(cliente.Id);
    }

    // Revisa los datos y, si están bien, los pasa al cliente.
    // Devuelve el mensaje de error, o null si todo está bien
    private async Task<string?> LlenarAsync(Cliente cliente, ClienteGuardarDto datos)
    {
        if (string.IsNullOrWhiteSpace(datos.Nombre))
        {
            return "El nombre es obligatorio.";
        }

        var nombre = datos.Nombre.Trim();

        if (await _db.Clientes.AnyAsync(c => c.Nombre == nombre && c.Id != cliente.Id))
        {
            return "Ya existe un cliente con ese nombre. Agrégale un apellido o un apodo.";
        }

        // Quita los guiones y espacios: 001-1234567-8 queda 00112345678
        var documento = datos.Documento?.Replace("-", "").Replace(" ", "");

        if (string.IsNullOrEmpty(documento))
        {
            documento = null;
        }
        else if (!documento.All(char.IsAsciiDigit) || documento.Length is not (9 or 11))
        {
            return "El documento debe ser una cédula (11 dígitos) o un RNC (9 dígitos).";
        }

        if (datos.LimiteCredito < 0)
        {
            return "El límite no puede ser negativo.";
        }

        cliente.Nombre = nombre;
        cliente.Telefono = string.IsNullOrWhiteSpace(datos.Telefono) ? null : datos.Telefono.Trim();
        cliente.Documento = documento;
        cliente.LimiteCredito = datos.LimiteCredito;

        return null;
    }

    // Inactivo: no se le puede fiar más, pero sí puede seguir abonando
    public async Task<ResultadoOperacion> CambiarEstadoAsync(int id, bool activo)
    {
        var cliente = await _db.Clientes.FirstOrDefaultAsync(c => c.Id == id);

        if (cliente == null)
        {
            return ResultadoOperacion.Fallo("Cliente no encontrado.");
        }

        cliente.Activo = activo;
        await _db.SaveChangesAsync();

        return ResultadoOperacion.Ok(cliente.Id);
    }

    // ==========================================
    // LA CUENTA (la "libreta")
    // ==========================================
    public async Task<CuentaClienteDto?> ObtenerCuentaAsync(int id)
    {
        var cliente = await ObtenerAsync(id);

        if (cliente == null)
        {
            return null;
        }

        var ventas = await _db.Ventas
            .AsNoTracking()
            .Where(v => v.ClienteId == id && v.FormaPago == FormaPago.Fiado)
            .ToListAsync();

        var abonos = await _db.Abonos
            .AsNoTracking()
            .Where(a => a.ClienteId == id)
            .ToListAsync();

        var ids = ventas.Select(v => v.UsuarioId)
            .Concat(abonos.Select(a => a.UsuarioId))
            .Distinct()
            .ToList();

        var nombres = await _db.Users
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre);

        // Las ventas suben la deuda y los abonos la bajan
        var movimientos = ventas
            .Select(v => new MovimientoCuentaDto
            {
                Fecha = v.Fecha,
                Concepto = $"Venta N.º {v.Numero}",
                Usuario = nombres.GetValueOrDefault(v.UsuarioId, "—"),
                Monto = v.Total,
                Anulado = v.FechaAnulacion != null,
                MotivoAnulacion = v.MotivoAnulacion
            })
            .Concat(abonos.Select(a => new MovimientoCuentaDto
            {
                AbonoId = a.Id,
                Fecha = a.Fecha,
                Concepto = $"Abono en {a.FormaPago.ToString().ToLower()}",
                Usuario = nombres.GetValueOrDefault(a.UsuarioId, "—"),
                Monto = -a.Monto,
                Anulado = a.FechaAnulacion != null,
                MotivoAnulacion = a.MotivoAnulacion
            }))
            .OrderBy(m => m.Fecha)
            .ToList();

        // El saldo se va arrastrando línea por línea. Lo anulado no cuenta
        var saldo = 0m;

        foreach (var movimiento in movimientos)
        {
            if (!movimiento.Anulado)
            {
                saldo += movimiento.Monto;
            }

            movimiento.Saldo = saldo;
        }

        return new CuentaClienteDto { Cliente = cliente, Movimientos = movimientos };
    }

    // ==========================================
    // ABONAR
    // ==========================================
    public async Task<ResultadoOperacion> AbonarAsync(
        int clienteId, decimal monto, FormaPago forma, string usuarioId)
    {
        if (monto <= 0)
        {
            return ResultadoOperacion.Fallo("El abono debe ser mayor que 0.");
        }

        if (monto != Math.Round(monto, 2))
        {
            return ResultadoOperacion.Fallo("El abono solo puede tener dos decimales.");
        }

        // Una deuda no se paga fiando
        if (!Enum.IsDefined(forma) || forma == FormaPago.Fiado)
        {
            return ResultadoOperacion.Fallo("Elige una forma de pago válida.");
        }

        // Transacción: sin ella, dos abonos a la vez podrían pasar de la deuda
        await using var transaccion = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : await _db.Database.BeginTransactionAsync();

        try
        {
            var cliente = await _db.Clientes.FirstOrDefaultAsync(c => c.Id == clienteId);

            if (cliente == null)
            {
                return ResultadoOperacion.Fallo("Cliente no encontrado.");
            }

            var deuda = await _db.CalcularDeudaAsync(clienteId);

            if (deuda <= 0)
            {
                return ResultadoOperacion.Fallo("Este cliente no debe nada.");
            }

            if (monto > deuda)
            {
                return ResultadoOperacion.Fallo($"El abono es mayor que la deuda, que es RD$ {deuda:N2}.");
            }

            if (forma == FormaPago.Efectivo)
            {
                var caja = await _db.BuscarCajaAbiertaAsync();

                if (caja == null)
                {
                    return ResultadoOperacion.Fallo("La caja está cerrada. Ábrela para recibir efectivo.");
                }

                _db.MoverEfectivo(caja, TipoMovimientoCaja.Abono, monto, $"Abono de {cliente.Nombre}", usuarioId);
            }

            _db.Abonos.Add(new Abono
            {
                ClienteId = clienteId,
                Monto = monto,
                FormaPago = forma,
                UsuarioId = usuarioId,
                Fecha = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
            await transaccion.CommitAsync();

            return ResultadoOperacion.Ok(clienteId);
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.InnerException is DbUpdateException)
        {
            return ResultadoOperacion.Fallo(
                "No se pudo guardar el abono porque otra operación modificó los datos al mismo tiempo. Inténtalo de nuevo.");
        }
    }

    // ==========================================
    // ANULAR UN ABONO
    // ==========================================
    public async Task<ResultadoOperacion> AnularAbonoAsync(int abonoId, string? motivo, string usuarioId)
    {
        await using var transaccion = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : await _db.Database.BeginTransactionAsync();

        var clienteId = 0;

        try
        {
            var abono = await _db.Abonos
                .Include(a => a.Cliente)
                .FirstOrDefaultAsync(a => a.Id == abonoId);

            if (abono == null)
            {
                return ResultadoOperacion.Fallo("Abono no encontrado.");
            }

            clienteId = abono.ClienteId;
            motivo = motivo?.Trim();

            if (string.IsNullOrEmpty(motivo))
            {
                return FalloDeAbono("Escribe el motivo de la anulación.", clienteId);
            }

            if (motivo.Length > 200)
            {
                return FalloDeAbono("El motivo no puede superar los 200 caracteres.", clienteId);
            }

            if (abono.FechaAnulacion != null)
            {
                return FalloDeAbono("Ese abono ya estaba anulado.", clienteId);
            }

            // El efectivo sale de la caja que está abierta ahora
            if (abono.FormaPago == FormaPago.Efectivo)
            {
                var caja = await _db.BuscarCajaAbiertaAsync();

                if (caja == null)
                {
                    return FalloDeAbono("La caja está cerrada. Ábrela para anular un abono en efectivo.", clienteId);
                }

                _db.MoverEfectivo(caja, TipoMovimientoCaja.Anulacion, -abono.Monto,
                    $"Anulación de un abono de {abono.Cliente.Nombre}", usuarioId);
            }

            // La deuda sube sola, porque se calcula sin los abonos anulados
            abono.FechaAnulacion = DateTime.UtcNow;
            abono.UsuarioAnulacionId = usuarioId;
            abono.MotivoAnulacion = motivo;

            await _db.SaveChangesAsync();
            await transaccion.CommitAsync();

            return ResultadoOperacion.Ok(clienteId);
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.InnerException is DbUpdateException)
        {
            return FalloDeAbono(
                "No se pudo anular el abono porque otra operación modificó los datos al mismo tiempo. Inténtalo de nuevo.",
                clienteId);
        }
    }

    // El Id permite volver a la cuenta del cliente aunque haya fallado
    private static ResultadoOperacion FalloDeAbono(string error, int clienteId)
    {
        var fallo = ResultadoOperacion.Fallo(error);
        fallo.Id = clienteId;
        return fallo;
    }
}