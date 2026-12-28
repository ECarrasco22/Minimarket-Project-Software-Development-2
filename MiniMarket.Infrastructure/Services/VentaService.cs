using System.Data;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Services;

public class VentaService : IVentaService
{
    // Una devuelta mayor que esto casi siempre es un error al escribir el monto,
    // o el lector de códigos de barras escribiendo en ese campo
    private const decimal DevueltaMaxima = 10_000m;

    private readonly AppDbContext _db;

    public VentaService(AppDbContext db)
    {
        _db = db;
    }

    // ==========================================
    // CONFIRMAR UNA VENTA
    // ==========================================
    public async Task<ResultadoVenta> ConfirmarAsync(ConfirmarVentaDto datos, string usuarioId)
    {
        // 1. Validaciones básicas
        var items = datos.Items;

        if (items == null || items.Count == 0)
        {
            return ResultadoVenta.Fallo("Agrega al menos un producto a la venta.");
        }

        if (items.Any(i => i.Cantidad <= 0))
        {
            return ResultadoVenta.Fallo("Todas las cantidades deben ser mayores que 0.");
        }

        if (!Enum.IsDefined(datos.FormaPago))
        {
            return ResultadoVenta.Fallo("Elige una forma de pago válida.");
        }

        // 2. Si el mismo producto viene en dos líneas, se suman
        var lineas = items
            .GroupBy(i => i.ProductoId)
            .Select(g => new { ProductoId = g.Key, Cantidad = g.Sum(i => i.Cantidad) })
            .ToList();

        // 3. Transacción. En SQL Server usa el nivel más estricto; en las pruebas
        //    (base en memoria) ese nivel no existe, por eso la comprobación
        await using var transaccion = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : await _db.Database.BeginTransactionAsync();

        try
        {
            // 4. Cargar los productos (el filtro global ya limita a esta tienda)
            var ids = lineas.Select(l => l.ProductoId).ToList();
            var productos = await _db.Productos
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            // 5. Validar existencia, estado y stock de TODAS las líneas
            var errores = new List<string>();

            foreach (var linea in lineas)
            {
                if (!productos.TryGetValue(linea.ProductoId, out var producto))
                {
                    errores.Add("Uno de los productos ya no existe.");
                    continue;
                }

                if (!producto.Activo)
                {
                    errores.Add($"El producto \"{producto.Nombre}\" está inactivo.");
                    continue;
                }

                if (linea.Cantidad > producto.StockActual)
                {
                    errores.Add($"Stock insuficiente de \"{producto.Nombre}\". Disponible: {producto.StockActual}.");
                }
            }

            if (errores.Count > 0)
            {
                await transaccion.RollbackAsync();
                return ResultadoVenta.Fallo(errores.ToArray());
            }

            // 6. Revisar el pago antes de tocar el stock. El total lo calcula el servidor
            var total = lineas.Sum(l => productos[l.ProductoId].PrecioVenta * l.Cantidad);
            decimal? montoRecibido = null;
            Caja? caja = null;

            if (datos.FormaPago == FormaPago.Efectivo)
            {
                var errorPago = RevisarEfectivo(datos.MontoRecibido, total);

                if (errorPago != null)
                {
                    await transaccion.RollbackAsync();
                    return ResultadoVenta.Fallo(errorPago);
                }

                // El efectivo tiene que entrar en una caja abierta
                caja = await _db.BuscarCajaAbiertaAsync();

                if (caja == null)
                {
                    await transaccion.RollbackAsync();
                    return ResultadoVenta.Fallo("La caja está cerrada. Ábrela para cobrar en efectivo.");
                }

                montoRecibido = datos.MontoRecibido;
            }

            int? clienteId = null;

            if (datos.FormaPago == FormaPago.Fiado)
            {
                var errorFiado = await RevisarFiadoAsync(datos.ClienteId, total);

                if (errorFiado != null)
                {
                    await transaccion.RollbackAsync();
                    return ResultadoVenta.Fallo(errorFiado);
                }

                clienteId = datos.ClienteId;
            }

            // 7. Número consecutivo dentro de la tienda
            var ultimo = await _db.Ventas.MaxAsync(v => (int?)v.Numero) ?? 0;

            // 8. Crear la venta con sus detalles. El precio sale de la base de datos
            var venta = new Venta
            {
                Numero = ultimo + 1,
                Fecha = DateTime.UtcNow,
                UsuarioId = usuarioId,
                Total = total,
                FormaPago = datos.FormaPago,
                MontoRecibido = montoRecibido,
                ClienteId = clienteId
            };

            // El comprobante se revisa antes de tocar el stock
            var errorComprobante = await AsignarComprobanteAsync(venta, datos);

            if (errorComprobante != null)
            {
                await transaccion.RollbackAsync();
                return ResultadoVenta.Fallo(errorComprobante);
            }

            foreach (var linea in lineas)
            {
                var producto = productos[linea.ProductoId];
                var subtotal = producto.PrecioVenta * linea.Cantidad;
                var porcentaje = producto.TasaItbis.Porcentaje();

                venta.Detalles.Add(new DetalleVenta
                {
                    Producto = producto,
                    Cantidad = linea.Cantidad,
                    PrecioUnitario = producto.PrecioVenta,
                    CostoUnitario = producto.CostoCompra,
                    Subtotal = subtotal,
                    PorcentajeItbis = porcentaje,
                    Itbis = subtotal.ItbisIncluido(porcentaje)
                });

                producto.StockActual -= linea.Cantidad;
            }

            _db.Ventas.Add(venta);
            await _db.SaveChangesAsync();   // aquí se genera venta.Id

            // 9. Un movimiento de inventario por cada producto vendido
            foreach (var linea in lineas)
            {
                var producto = productos[linea.ProductoId];

                _db.MovimientosInventario.Add(new MovimientoInventario
                {
                    Producto = producto,
                    Tipo = TipoMovimiento.Venta,
                    Cantidad = -linea.Cantidad,
                    StockResultante = producto.StockActual,
                    VentaId = venta.Id,
                    UsuarioId = usuarioId,
                    Fecha = venta.Fecha
                });
            }

            // 10. A la caja entra el total: la devuelta sale del mismo dinero
            if (caja != null)
            {
                _db.MoverEfectivo(caja, TipoMovimientoCaja.Venta, total, $"Venta N.º {venta.Numero}", usuarioId);
            }

            await _db.SaveChangesAsync();

            await transaccion.CommitAsync();
            return ResultadoVenta.Ok(venta.Id, venta.Numero, venta.Total, montoRecibido - total, venta.Ncf);
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.InnerException is DbUpdateException)
        {
            // Dos operaciones simultáneas chocaron (número repetido o bloqueo).
            // Al salir del método, "await using" deshace la transacción
            return ResultadoVenta.Fallo(
                "No se pudo guardar la venta porque otra operación modificó los datos al mismo tiempo. Inténtalo de nuevo.");
        }
    }

    // Devuelve el mensaje de error, o null si el pago está bien
    private static string? RevisarEfectivo(decimal? recibido, decimal total)
    {
        if (recibido == null)
        {
            return "Escribe con cuánto paga el cliente.";
        }

        if (recibido != Math.Round(recibido.Value, 2))
        {
            return "El monto recibido solo puede tener dos decimales.";
        }

        if (recibido < total)
        {
            return $"El monto recibido no alcanza. El total es RD$ {total:N2}.";
        }

        if (recibido - total > DevueltaMaxima)
        {
            return "La devuelta es demasiado alta. Revisa el monto recibido.";
        }

        return null;
    }

    // Le pone a la venta el próximo NCF. Devuelve el mensaje de error, o null si salió bien
    private async Task<string?> AsignarComprobanteAsync(Venta venta, ConfirmarVentaDto datos)
    {
        if (!Enum.IsDefined(datos.Comprobante))
        {
            return "Elige un tipo de comprobante válido.";
        }

        var esCredito = datos.Comprobante == TipoComprobante.CreditoFiscal;
        var secuencia = await _db.SecuenciasComprobantes.FirstOrDefaultAsync(s => s.Tipo == datos.Comprobante);

        if (secuencia == null)
        {
            // Sin secuencia de consumo se vende igual que antes, sin comprobante
            return esCredito ? "La tienda no tiene comprobantes de crédito fiscal." : null;
        }

        if (secuencia.Siguiente > secuencia.Hasta)
        {
            return $"Se acabaron los comprobantes: {datos.Comprobante.Nombre()}. El Admin debe registrar otra secuencia.";
        }

        if (secuencia.Vence < DocumentoFiscal.Hoy())
        {
            return $"La secuencia de crédito fiscal venció el {secuencia.Vence:dd/MM/yyyy}.";
        }

        if (esCredito)
        {
            var rnc = DocumentoFiscal.Limpiar(datos.RncCliente);
            var nombre = datos.NombreFiscal?.Trim();

            if (rnc == null)
            {
                return "El RNC del cliente debe tener 9 dígitos, o 11 si es una cédula.";
            }

            if (string.IsNullOrEmpty(nombre) || nombre.Length > 150)
            {
                return "Escribe el nombre o la razón social del cliente, con 150 caracteres como máximo.";
            }

            venta.RncCliente = rnc;
            venta.NombreFiscal = nombre;
        }

        venta.TipoComprobante = datos.Comprobante;
        venta.Ncf = datos.Comprobante.FormarNcf(secuencia.Siguiente);
        venta.VenceNcf = secuencia.Vence;

        // Se guarda junto con la venta: si la venta falla, el número no se gasta
        secuencia.Siguiente++;

        return null;
    }

    // Devuelve el mensaje de error, o null si se le puede fiar
    private async Task<string?> RevisarFiadoAsync(int? clienteId, decimal total)
    {
        // El filtro global ya limita a los clientes de esta tienda
        var cliente = await _db.Clientes.FirstOrDefaultAsync(c => c.Id == clienteId);

        if (cliente == null)
        {
            return "Elige a qué cliente le vas a fiar.";
        }

        if (!cliente.Activo)
        {
            return $"{cliente.Nombre} está inactivo. No se le puede fiar.";
        }

        if (cliente.LimiteCredito is decimal limite)
        {
            var deuda = await _db.CalcularDeudaAsync(cliente.Id);

            if (deuda + total > limite)
            {
                return $"{cliente.Nombre} pasaría de su límite de RD$ {limite:N2}. Debe RD$ {deuda:N2}.";
            }
        }

        return null;
    }

    // ==========================================
    // ANULAR UNA VENTA
    // ==========================================
    public async Task<ResultadoOperacion> AnularAsync(int id, string? motivo, string usuarioId)
    {
        // 1. Validar el motivo (no necesita la base de datos)
        motivo = motivo?.Trim();

        if (string.IsNullOrEmpty(motivo))
        {
            return ResultadoOperacion.Fallo("Escribe el motivo de la anulación.");
        }

        if (motivo.Length > 200)
        {
            return ResultadoOperacion.Fallo("El motivo no puede superar los 200 caracteres.");
        }

        // 2. Transacción (igual que al vender)
        await using var transaccion = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : await _db.Database.BeginTransactionAsync();

        try
        {
            // 3. La venta con sus líneas y productos (el filtro global limita a esta tienda)
            var venta = await _db.Ventas
                .Include(v => v.Detalles)
                .ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (venta == null)
            {
                return ResultadoOperacion.Fallo("Venta no encontrada.");
            }

            // Sin esta revisión, anular dos veces sumaría el stock dos veces
            if (venta.FechaAnulacion != null)
            {
                return ResultadoOperacion.Fallo($"La venta N.º {venta.Numero} ya estaba anulada.");
            }

            // Si se pagó en efectivo, ese dinero sale de la caja que está abierta ahora,
            // aunque la venta sea de otro día
            if (venta.FormaPago == FormaPago.Efectivo)
            {
                var caja = await _db.BuscarCajaAbiertaAsync();

                if (caja == null)
                {
                    return ResultadoOperacion.Fallo(
                        "La caja está cerrada. Ábrela para devolver el efectivo de esta venta.");
                }

                _db.MoverEfectivo(caja, TipoMovimientoCaja.Anulacion, -venta.Total,
                    $"Anulación de la venta N.º {venta.Numero}", usuarioId);
            }

            // 4. Marcar la venta. No se borra ni se cambia su total
            venta.FechaAnulacion = DateTime.UtcNow;
            venta.UsuarioAnulacionId = usuarioId;
            venta.MotivoAnulacion = motivo;

            // 5. Regresar cada producto y dejar el rastro. Un producto inactivo también regresa
            foreach (var detalle in venta.Detalles)
            {
                detalle.Producto.StockActual += detalle.Cantidad;

                _db.MovimientosInventario.Add(new MovimientoInventario
                {
                    Producto = detalle.Producto,
                    Tipo = TipoMovimiento.Anulacion,
                    Cantidad = detalle.Cantidad,
                    StockResultante = detalle.Producto.StockActual,
                    Motivo = $"Venta N.º {venta.Numero}: {motivo}",
                    VentaId = venta.Id,
                    UsuarioId = usuarioId,
                    Fecha = venta.FechaAnulacion.Value
                });
            }

            await _db.SaveChangesAsync();
            await transaccion.CommitAsync();

            return ResultadoOperacion.Ok(venta.Id);
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.InnerException is DbUpdateException)
        {
            return ResultadoOperacion.Fallo(
                "No se pudo anular la venta porque otra operación modificó los datos al mismo tiempo. Inténtalo de nuevo.");
        }
    }

    // ==========================================
    // HISTORIAL
    // ==========================================
    public async Task<List<VentaListadoDto>> ListarAsync(string? usuarioId, int limite = 100)
    {
        var consulta = _db.Ventas.AsNoTracking();

        if (usuarioId != null)
        {
            consulta = consulta.Where(v => v.UsuarioId == usuarioId);
        }

        var ventas = await consulta
            .OrderByDescending(v => v.Numero)
            .Take(limite)
            .Select(v => new
            {
                v.Id,
                v.Numero,
                v.Ncf,
                v.Fecha,
                v.Total,
                v.FormaPago,
                Cliente = v.Cliente == null ? null : v.Cliente.Nombre,
                v.FechaAnulacion,
                v.UsuarioId,
                Articulos = v.Detalles.Sum(d => d.Cantidad)
            })
            .ToListAsync();

        var nombres = await NombresDeUsuariosAsync(
            ventas.Select(v => v.UsuarioId).Distinct().ToList());

        return ventas.Select(v => new VentaListadoDto
        {
            Id = v.Id,
            Numero = v.Numero,
            Ncf = v.Ncf,
            Fecha = v.Fecha,
            Total = v.Total,
            FormaPago = v.FormaPago,
            Cliente = v.Cliente,
            Anulada = v.FechaAnulacion != null,
            Articulos = v.Articulos,
            Vendedor = nombres.GetValueOrDefault(v.UsuarioId, "—")
        }).ToList();
    }

    // ==========================================
    // DETALLE DE UNA VENTA
    // ==========================================
    public async Task<VentaDetalleDto?> ObtenerAsync(int id, string? usuarioId)
    {
        var venta = await _db.Ventas
            .AsNoTracking()
            .Where(v => v.Id == id && (usuarioId == null || v.UsuarioId == usuarioId))
            .Select(v => new
            {
                v.Id,
                v.Numero,
                v.Fecha,
                v.Total,
                v.FormaPago,
                v.MontoRecibido,
                Cliente = v.Cliente == null ? null : v.Cliente.Nombre,
                v.UsuarioId,
                v.FechaAnulacion,
                v.UsuarioAnulacionId,
                v.MotivoAnulacion,
                v.TipoComprobante,
                v.Ncf,
                v.VenceNcf,
                v.RncCliente,
                v.NombreFiscal,
                Lineas = v.Detalles.Select(d => new LineaVentaDto
                {
                    Producto = d.Producto.Nombre,
                    Codigo = d.Producto.Codigo,
                    Cantidad = d.Cantidad,
                    PrecioUnitario = d.PrecioUnitario,
                    Subtotal = d.Subtotal,
                    PorcentajeItbis = d.PorcentajeItbis,
                    Itbis = d.Itbis
                }).ToList()
            })
            .FirstOrDefaultAsync();

        if (venta == null)
        {
            return null;
        }

        // Quien vendió y, si está anulada, quien la anuló
        var ids = new List<string> { venta.UsuarioId };

        if (venta.UsuarioAnulacionId != null)
        {
            ids.Add(venta.UsuarioAnulacionId);
        }

        var nombres = await NombresDeUsuariosAsync(ids);

        return new VentaDetalleDto
        {
            Id = venta.Id,
            Numero = venta.Numero,
            Fecha = venta.Fecha,
            Total = venta.Total,
            FormaPago = venta.FormaPago,
            MontoRecibido = venta.MontoRecibido,
            Cliente = venta.Cliente,
            Vendedor = nombres.GetValueOrDefault(venta.UsuarioId, "—"),
            FechaAnulacion = venta.FechaAnulacion,
            AnuladaPor = venta.UsuarioAnulacionId == null
                ? null
                : nombres.GetValueOrDefault(venta.UsuarioAnulacionId, "—"),
            MotivoAnulacion = venta.MotivoAnulacion,
            TipoComprobante = venta.TipoComprobante,
            Ncf = venta.Ncf,
            VenceNcf = venta.VenceNcf,
            RncCliente = venta.RncCliente,
            NombreFiscal = venta.NombreFiscal,
            Lineas = venta.Lineas
        };
    }

    // ==========================================
    // AYUDA: nombres de los vendedores
    // ==========================================
    private async Task<Dictionary<string, string>> NombresDeUsuariosAsync(List<string> ids)
    {
        return await _db.Users
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre);
    }
}