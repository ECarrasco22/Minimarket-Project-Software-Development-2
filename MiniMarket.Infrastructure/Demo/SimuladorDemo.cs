using MiniMarket.Domain.Entities;
using MiniMarket.Domain.Enums;

namespace MiniMarket.Infrastructure.Demo;

// Quiénes trabajan en la tienda de ejemplo
public record EquipoDemo(string Admin, string CajeraManana, string CajeroTarde);

// Un movimiento de inventario y la venta o compra que lo causó.
// Van juntos porque el Id de la venta no existe hasta que se guarda
public record MovimientoDemo(MovimientoInventario Movimiento, Venta? Venta = null, Compra? Compra = null);

// Vive los últimos meses de la tienda, minuto a minuto, con las mismas reglas que los
// servicios reales: no vende sin stock, no fía por encima del límite y no
// cobra efectivo con la caja cerrada. No toca la base de datos
public class SimuladorDemo
{
    private const int HorasUtc = -4;            // República Dominicana, todo el año
    private const decimal FondoDeCaja = 2_000m;

    // La semilla hace que cada carga del mismo día salga igual
    private readonly Random _azar = new(2026);
    private readonly CatalogoDemo _catalogo;
    private readonly EquipoDemo _equipo;
    private readonly DateTime _ahora;
    private readonly int _dias;
    private readonly int _ventasPorDia;
    private readonly DateOnly _primerDia;

    // Lo que tiene que pasar, ordenado por hora
    private readonly PriorityQueue<Action, DateTime> _agenda = new();
    private DateTime _reloj;
    private Caja? _caja;

    private readonly Dictionary<Cliente, decimal> _deudas = new();
    private readonly double _popularidadTotal;

    public List<Venta> Ventas { get; } = new();
    public List<Compra> Compras { get; } = new();
    public List<MovimientoDemo> Movimientos { get; } = new();
    public List<Caja> Cajas { get; } = new();
    public List<Abono> Abonos { get; } = new();
    public SecuenciaComprobante Consumo { get; }
    public SecuenciaComprobante CreditoFiscal { get; }

    // Los productos y clientes del catálogo ya deben tener su Id
    public SimuladorDemo(CatalogoDemo catalogo, EquipoDemo equipo, DateTime ahoraUtc, int dias = 180, int ventasPorDia = 120)
    {
        _catalogo = catalogo;
        _equipo = equipo;
        _ahora = ahoraUtc;
        _dias = dias;
        _ventasPorDia = ventasPorDia;
        _primerDia = DateOnly.FromDateTime(ahoraUtc.AddHours(HorasUtc)).AddDays(-dias);
        _popularidadTotal = catalogo.Productos.Where(p => p.Producto.Activo).Sum(p => p.Popularidad);

        Consumo = new() { Tipo = TipoComprobante.Consumo, Desde = 1, Hasta = 100_000, Siguiente = 1 };
        CreditoFiscal = new()
        {
            Tipo = TipoComprobante.CreditoFiscal,
            Desde = 1,
            Hasta = 5_000,
            Siguiente = 1,
            Vence = new DateOnly(ahoraUtc.Year + 1, 12, 31)
        };
    }

    // ==========================================
    // EL CALENDARIO
    // ==========================================
    public void Simular()
    {
        var turnos = new List<(DateTime Abre, DateTime Cierra, string Cajero)>();

        for (var i = 0; i <= _dias; i++)
        {
            var dia = _primerDia.AddDays(i);
            turnos.Add((Hora(dia, 7, 0), Hora(dia, 14, 30), _equipo.CajeraManana));
            turnos.Add((Hora(dia, 14, 35), Hora(dia, 22, 30), _equipo.CajeroTarde));
        }

        // El último turno que alcanzó a abrir se queda abierto, para poder vender en la demostración
        turnos.RemoveAll(t => t.Abre > _ahora);

        _reloj = Hora(_primerDia, 6, 0);
        RegistrarStockInicial();

        for (var i = 0; i < turnos.Count; i++)
        {
            PlanearTurno(turnos[i].Abre, turnos[i].Cierra, turnos[i].Cajero, seCierra: i < turnos.Count - 1);
        }

        for (var i = 0; i <= _dias; i++)
        {
            PlanearCompras(_primerDia.AddDays(i));
            PlanearAjustes(_primerDia.AddDays(i));
        }

        // Cada acción puede agendar otras (una venta agenda su anulación)
        while (_agenda.TryDequeue(out var accion, out var hora))
        {
            if (hora > _ahora)
            {
                break;
            }

            _reloj = hora;
            accion();
        }
    }

    private static DateTime Hora(DateOnly dia, int hora, int minuto)
        => DateTime.SpecifyKind(dia.ToDateTime(new TimeOnly(hora, minuto)).AddHours(-HorasUtc), DateTimeKind.Utc);

    private void PlanearTurno(DateTime abre, DateTime cierra, string cajero, bool seCierra)
    {
        _agenda.Enqueue(() => AbrirCaja(cajero), abre);

        var dia = DateOnly.FromDateTime(abre.AddHours(HorasUtc));
        var esManana = cajero == _equipo.CajeraManana;

        // La tarde vende más que la mañana
        var cantidad = (int)(_ventasPorDia * Movida(dia) * (esManana ? 0.42 : 0.58) * (0.9 + _azar.NextDouble() * 0.2));

        for (var i = 0; i < cantidad; i++)
        {
            _agenda.Enqueue(() => Vender(cajero, cierra), HoraDeVenta(abre, cierra));
        }

        foreach (var cliente in _catalogo.Clientes)
        {
            // Los turnos son dos al día, por eso las probabilidades son bajas
            if (_azar.NextDouble() < (EsQuincena(dia) ? 0.22 : 0.015))
            {
                _agenda.Enqueue(() => Abonar(cliente, cajero, cierra), HoraDeVenta(abre, cierra));
            }
        }

        if (_azar.NextDouble() < 0.35)
        {
            var (motivo, monto) = Elegir(
                ("Pago al muchacho del delivery", -500m), ("Compra de fundas plásticas", -350m),
                ("Pago de la basura", -300m), ("Gasolina del motor", -400m), ("Menudo traído del banco", 1_000m));

            _agenda.Enqueue(() => MoverCaja(
                monto > 0 ? TipoMovimientoCaja.Entrada : TipoMovimientoCaja.Salida, monto, motivo, cajero),
                HoraDeVenta(abre, cierra));
        }

        if (seCierra)
        {
            _agenda.Enqueue(RetirarParaElBanco, cierra.AddMinutes(-4));
            _agenda.Enqueue(() => CerrarCaja(cajero), cierra);
        }
    }

    // Qué tan movido es el día, comparado con uno normal
    private double Movida(DateOnly dia)
    {
        var porDia = dia.DayOfWeek switch
        {
            DayOfWeek.Friday => 1.25,
            DayOfWeek.Saturday => 1.4,
            DayOfWeek.Sunday => 1.15,
            DayOfWeek.Monday => 0.85,
            _ => 1.0
        };
        var porFecha = (dia.Month, dia.Day) switch
        {
            (12, 24) or (12, 31) => 1.4,
            (12, 25) or (1, 1) => 0.6,
            _ => EsQuincena(dia) ? 1.2 : 1.0
        };

        // El negocio va creciendo
        var avance = (dia.DayNumber - _primerDia.DayNumber) / (double)_dias;

        return porDia * porFecha * (0.7 + 0.5 * avance);
    }

    private static bool EsQuincena(DateOnly dia) => dia.Day is 15 or 16 or 30 or 31 or 1;

    // Más gente al mediodía y a partir de las 5 de la tarde
    private DateTime HoraDeVenta(DateTime abre, DateTime cierra)
    {
        while (true)
        {
            var hora = abre.AddMinutes(3).AddSeconds(_azar.NextDouble() * ((cierra - abre).TotalSeconds - 600));
            var movida = hora.AddHours(HorasUtc).Hour switch
            {
                11 or 12 => 0.9,
                18 or 19 => 1.0,
                17 or 20 => 0.8,
                7 or 13 => 0.6,
                _ => 0.45
            };

            if (_azar.NextDouble() < movida)
            {
                return hora;
            }
        }
    }

    private T Elegir<T>(params T[] opciones) => opciones[_azar.Next(opciones.Length)];

    // ==========================================
    // INVENTARIO Y COMPRAS
    // ==========================================
    private double DemandaDiaria(ProductoDemo p)
        => _ventasPorDia * 2.6 * p.Popularidad / _popularidadTotal * (p.Maximo + 2) / 3;

    private void RegistrarStockInicial()
    {
        foreach (var p in _catalogo.Productos)
        {
            p.Producto.StockMinimo = Math.Max(3, (int)Math.Round(DemandaDiaria(p) * 1.5));
            MoverStock(p.Producto, EnCajas(Math.Max(8, DemandaDiaria(p) * 12)),
                TipoMovimiento.Ajuste, _equipo.Admin, "Stock inicial");
        }
    }

    // Los suplidores venden por cajas de 6
    private static int EnCajas(double cantidad) => (int)Math.Ceiling(cantidad / 6) * 6;

    private void MoverStock(
        Producto producto, int cantidad, TipoMovimiento tipo, string usuario,
        string? motivo = null, Venta? venta = null, Compra? compra = null)
    {
        producto.StockActual += cantidad;

        Movimientos.Add(new MovimientoDemo(new MovimientoInventario
        {
            ProductoId = producto.Id,
            Tipo = tipo,
            Cantidad = cantidad,
            StockResultante = producto.StockActual,
            Motivo = motivo,
            UsuarioId = usuario,
            Fecha = _reloj
        }, venta, compra));
    }

    // Cada suplidor pasa dos días fijos por semana, de lunes a sábado
    private void PlanearCompras(DateOnly dia)
    {
        for (var i = 0; i < _catalogo.Suplidores.Count; i++)
        {
            var suplidor = _catalogo.Suplidores[i];
            var primerDia = i % 3 + 1;

            if (suplidor.Activo && ((int)dia.DayOfWeek == primerDia || (int)dia.DayOfWeek == primerDia + 3))
            {
                _agenda.Enqueue(() => Comprar(suplidor), Hora(dia, 8 + i % 4, _azar.Next(60)));
            }
        }
    }

    private void Comprar(Suplidor suplidor)
    {
        var compra = new Compra
        {
            Fecha = _reloj,
            SuplidorId = suplidor.Id,
            NombreSuplidor = suplidor.Nombre,
            UsuarioId = _equipo.Admin
        };
        var pedido = new List<(Producto Producto, int Cantidad)>();

        foreach (var p in _catalogo.Productos.Where(p => p.Suplidor == suplidor && p.Producto.Activo))
        {
            // Se pide cuando no alcanza para llegar cómodo a la próxima visita
            var demanda = DemandaDiaria(p) * Movida(DateOnly.FromDateTime(_reloj.AddHours(HorasUtc)));

            if (p.Popularidad == 0 || p.Producto.StockActual > Math.Max(p.Producto.StockMinimo, demanda * 9))
            {
                continue;
            }

            // A veces el suplidor no trae un producto
            if (_azar.NextDouble() < 0.06)
            {
                continue;
            }

            var cantidad = EnCajas(Math.Max(6, demanda * 12 - p.Producto.StockActual));

            // El costo sube o baja un poco, sin acercarse al precio de venta
            var costo = Math.Round(p.Producto.CostoCompra * (decimal)(0.98 + _azar.NextDouble() * 0.041), 2);
            costo = Math.Clamp(costo, Math.Round(p.Producto.PrecioVenta * 0.40m, 2), Math.Round(p.Producto.PrecioVenta * 0.85m, 2));

            p.Producto.CostoCompra = costo;
            pedido.Add((p.Producto, cantidad));

            compra.Detalles.Add(new DetalleCompra
            {
                ProductoId = p.Producto.Id,
                Cantidad = cantidad,
                CostoUnitario = costo,
                Subtotal = costo * cantidad
            });
        }

        if (pedido.Count == 0)
        {
            return;
        }

        compra.Numero = Compras.Count + 1;
        compra.Total = compra.Detalles.Sum(d => d.Subtotal);
        Compras.Add(compra);

        foreach (var (producto, cantidad) in pedido)
        {
            MoverStock(producto, cantidad, TipoMovimiento.Compra, _equipo.Admin, compra: compra);
        }
    }

    private void PlanearAjustes(DateOnly dia)
    {
        if (_azar.NextDouble() < 0.4)
        {
            _agenda.Enqueue(Ajustar, Hora(dia, 10, _azar.Next(60)));
        }
    }

    private void Ajustar()
    {
        var producto = Elegir(_catalogo.Productos.Where(p => p.Popularidad > 1).ToArray()).Producto;
        var (motivo, cantidad) = Elegir(
            ("Producto vencido", -2), ("Se dañó al descargar", -1), ("Consumo de la casa", -1),
            ("Conteo físico: faltaba", -1), ("Conteo físico: sobraba", 1));

        if (producto.StockActual + cantidad >= 0)
        {
            MoverStock(producto, cantidad, TipoMovimiento.Ajuste, _equipo.Admin, motivo);
        }
    }

    // ==========================================
    // VENTAS
    // ==========================================
    private void Vender(string cajero, DateTime cierre)
    {
        var vendedor = _azar.NextDouble() < 0.05 ? _equipo.Admin : cajero;
        var venta = new Venta { Fecha = _reloj, UsuarioId = vendedor };
        var productos = new List<Producto>();
        var lineas = 1 + (int)(Math.Pow(_azar.NextDouble(), 1.7) * 6);

        for (var i = 0; i < lineas; i++)
        {
            var p = ElegirProducto();
            var azar = _azar.NextDouble();
            var cantidad = Math.Min(1 + (int)(azar * azar * p.Maximo), p.Producto.StockActual);

            // Sin stock no se vende, y un producto no se repite en la misma venta
            if (cantidad == 0 || productos.Contains(p.Producto))
            {
                continue;
            }

            var subtotal = p.Producto.PrecioVenta * cantidad;
            var porcentaje = p.Producto.TasaItbis.Porcentaje();

            productos.Add(p.Producto);
            venta.Detalles.Add(new DetalleVenta
            {
                ProductoId = p.Producto.Id,
                Cantidad = cantidad,
                PrecioUnitario = p.Producto.PrecioVenta,
                CostoUnitario = p.Producto.CostoCompra,
                Subtotal = subtotal,
                PorcentajeItbis = porcentaje,
                Itbis = subtotal.ItbisIncluido(porcentaje)
            });
        }

        if (productos.Count == 0)
        {
            return;
        }

        venta.Numero = Ventas.Count + 1;
        venta.Total = venta.Detalles.Sum(d => d.Subtotal);
        Cobrar(venta, vendedor);
        PonerComprobante(venta);
        Ventas.Add(venta);

        foreach (var (producto, detalle) in productos.Zip(venta.Detalles))
        {
            MoverStock(producto, -detalle.Cantidad, TipoMovimiento.Venta, vendedor, venta: venta);
        }

        // De cada 200 ventas, una se anula a los pocos minutos y antes de cerrar la caja
        if (_azar.NextDouble() < 0.005)
        {
            var hora = _reloj.AddMinutes(_azar.Next(2, 20));

            if (hora < cierre)
            {
                _agenda.Enqueue(() => Anular(venta, productos), hora);
            }
        }
    }

    private ProductoDemo ElegirProducto()
    {
        var punto = _azar.NextDouble() * _popularidadTotal;

        foreach (var p in _catalogo.Productos.Where(p => p.Producto.Activo && p.Popularidad > 0))
        {
            punto -= p.Popularidad;

            if (punto <= 0)
            {
                return p;
            }
        }

        return _catalogo.Productos[0];
    }

    private void Cobrar(Venta venta, string vendedor)
    {
        var azar = _azar.NextDouble();

        if (azar < 0.13)
        {
            var cliente = Elegir(_catalogo.Clientes.Where(c => c.Activo).ToArray());
            var deuda = _deudas.GetValueOrDefault(cliente);

            if (cliente.LimiteCredito == null ? deuda < 6_000 : deuda + venta.Total <= cliente.LimiteCredito)
            {
                venta.FormaPago = FormaPago.Fiado;
                venta.ClienteId = cliente.Id;
                _deudas[cliente] = deuda + venta.Total;
                return;
            }
        }
        else if (azar < 0.24)
        {
            venta.FormaPago = FormaPago.Tarjeta;
            return;
        }
        else if (azar < 0.36)
        {
            venta.FormaPago = FormaPago.Transferencia;
            return;
        }

        venta.FormaPago = FormaPago.Efectivo;
        venta.MontoRecibido = ConCuantoPaga(venta.Total);
        MoverCaja(TipoMovimientoCaja.Venta, venta.Total, $"Venta N.º {venta.Numero}", vendedor);
    }

    // Paga exacto o con uno de los dos billetes que le siguen al total
    private decimal ConCuantoPaga(decimal total)
    {
        var billetes = new[] { 50m, 100m, 200m, 500m, 1_000m, 2_000m }
            .Select(b => Math.Ceiling(total / b) * b)
            .Distinct()
            .Order()
            .Take(2)
            .Prepend(total)
            .ToArray();

        return Elegir(billetes);
    }

    private void PonerComprobante(Venta venta)
    {
        var esCredito = venta.FormaPago != FormaPago.Fiado && _azar.NextDouble() < 0.02;
        var secuencia = esCredito ? CreditoFiscal : Consumo;

        if (esCredito)
        {
            (venta.RncCliente, venta.NombreFiscal) = Elegir(
                ("000000018", "Comedor La Buena Sazón SRL"), ("000000026", "Taller Mecánico Dos Ríos SRL"),
                ("000000034", "Salón de Belleza Nueva Imagen SRL"), ("000000042", "Colegio Los Almendros Verdes SRL"));
        }

        venta.TipoComprobante = secuencia.Tipo;
        venta.Ncf = secuencia.Tipo.FormarNcf(secuencia.Siguiente++);
        venta.VenceNcf = secuencia.Vence;
    }

    private void Anular(Venta venta, List<Producto> productos)
    {
        venta.FechaAnulacion = _reloj;
        venta.UsuarioAnulacionId = _equipo.Admin;
        venta.MotivoAnulacion = Elegir(
            "El cliente se arrepintió", "Se cobró un producto equivocado",
            "Se registró dos veces", "El cliente no tenía el dinero completo");

        foreach (var (producto, detalle) in productos.Zip(venta.Detalles))
        {
            MoverStock(producto, detalle.Cantidad, TipoMovimiento.Anulacion, _equipo.Admin,
                $"Venta N.º {venta.Numero}: {venta.MotivoAnulacion}", venta);
        }

        if (venta.FormaPago == FormaPago.Efectivo)
        {
            MoverCaja(TipoMovimientoCaja.Anulacion, -venta.Total, $"Anulación de la venta N.º {venta.Numero}", _equipo.Admin);
        }
        else if (venta.FormaPago == FormaPago.Fiado)
        {
            _deudas[_catalogo.Clientes.Single(c => c.Id == venta.ClienteId)] -= venta.Total;
        }
    }

    // ==========================================
    // ABONOS
    // ==========================================
    private void Abonar(Cliente cliente, string cajero, DateTime cierre)
    {
        var deuda = _deudas.GetValueOrDefault(cliente);

        if (deuda <= 0)
        {
            return;
        }

        // Unos saldan la cuenta y otros pagan una parte, en múltiplos de 50
        var parte = Math.Ceiling(deuda * (decimal)(0.3 + _azar.NextDouble() * 0.5) / 50) * 50;
        var monto = _azar.NextDouble() < 0.5 ? deuda : Math.Min(deuda, parte);
        var enEfectivo = _azar.NextDouble() < 0.7;
        var abono = new Abono
        {
            ClienteId = cliente.Id,
            Monto = monto,
            FormaPago = enEfectivo ? FormaPago.Efectivo : FormaPago.Transferencia,
            Fecha = _reloj,
            UsuarioId = cajero
        };

        Abonos.Add(abono);
        _deudas[cliente] = deuda - monto;

        if (enEfectivo)
        {
            MoverCaja(TipoMovimientoCaja.Abono, monto, $"Abono de {cliente.Nombre}", cajero);
        }

        var horaAnulacion = _reloj.AddMinutes(8);

        if (_azar.NextDouble() < 0.01 && horaAnulacion < cierre)
        {
            _agenda.Enqueue(() => AnularAbono(abono, cliente), horaAnulacion);
        }
    }

    private void AnularAbono(Abono abono, Cliente cliente)
    {
        abono.FechaAnulacion = _reloj;
        abono.UsuarioAnulacionId = _equipo.Admin;
        abono.MotivoAnulacion = "Se le registró al cliente equivocado";
        _deudas[cliente] += abono.Monto;

        if (abono.FormaPago == FormaPago.Efectivo)
        {
            MoverCaja(TipoMovimientoCaja.Anulacion, -abono.Monto, $"Anulación de un abono de {cliente.Nombre}", _equipo.Admin);
        }
    }

    // ==========================================
    // CAJA
    // ==========================================
    private decimal EnCaja => _caja!.MontoInicial + _caja.Movimientos.Sum(m => m.Monto);

    private void AbrirCaja(string cajero)
    {
        _caja = new Caja { FechaApertura = _reloj, UsuarioAperturaId = cajero, MontoInicial = FondoDeCaja };
        Cajas.Add(_caja);
    }

    private void MoverCaja(TipoMovimientoCaja tipo, decimal monto, string concepto, string usuario)
    {
        // Nadie saca más de lo que hay
        if (tipo == TipoMovimientoCaja.Salida && EnCaja + monto < 0)
        {
            return;
        }

        _caja!.Movimientos.Add(new MovimientoCaja
        {
            Tipo = tipo,
            Monto = monto,
            Concepto = concepto,
            Fecha = _reloj,
            UsuarioId = usuario
        });
    }

    private void RetirarParaElBanco()
    {
        var retiro = Math.Floor((EnCaja - 3_000) / 1_000) * 1_000;

        if (retiro > 0)
        {
            MoverCaja(TipoMovimientoCaja.Salida, -retiro, "Retiro para depositar en el banco", _equipo.Admin);
        }
    }

    // Casi siempre cuadra. A veces sobra o falta un poco
    private void CerrarCaja(string cajero)
    {
        var diferencia = _azar.NextDouble() switch
        {
            < 0.72 => 0m,
            < 0.97 => Elegir(-50m, -25m, -20m, -10m, -5m, 5m, 10m, 25m),
            _ => Elegir(-500m, -200m, 200m)
        };

        _caja!.FechaCierre = _reloj;
        _caja.UsuarioCierreId = cajero;
        _caja.MontoContado = EnCaja + diferencia;
        _caja.Nota = Math.Abs(diferencia) >= 200 ? "Se contó dos veces. Revisar con el Admin" : null;
        _caja = null;
    }
}