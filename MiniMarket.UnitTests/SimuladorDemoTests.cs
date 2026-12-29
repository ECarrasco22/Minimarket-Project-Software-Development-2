using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Demo;

namespace MiniMarket.UnitTests;

// Los datos de ejemplo tienen que cuadrar entre sí, como si se hubieran registrado a mano
public class SimuladorDemoTests
{
    // Un martes a las 3 de la tarde en República Dominicana
    private static readonly DateTime Ahora = new(2026, 12, 29, 19, 0, 0, DateTimeKind.Utc);

    private static (CatalogoDemo Catalogo, SimuladorDemo Demo) Simular(
        DateTime? ahora = null, int dias = 180, int ventasPorDia = 120)
    {
        var catalogo = new CatalogoDemo();

        // En la aplicación los Id los pone la base de datos
        for (var i = 0; i < catalogo.Productos.Count; i++) catalogo.Productos[i].Producto.Id = i + 1;
        for (var i = 0; i < catalogo.Clientes.Count; i++) catalogo.Clientes[i].Id = i + 1;
        for (var i = 0; i < catalogo.Suplidores.Count; i++) catalogo.Suplidores[i].Id = i + 1;

        var demo = new SimuladorDemo(catalogo, new EquipoDemo("admin", "caja1", "caja2"), ahora ?? Ahora, dias, ventasPorDia);
        demo.Simular();

        return (catalogo, demo);
    }

    [Fact]
    public void El_stock_es_la_suma_de_sus_movimientos_y_nunca_baja_de_cero()
    {
        var (catalogo, demo) = Simular();
        var porProducto = demo.Movimientos.Select(m => m.Movimiento).ToLookup(m => m.ProductoId);

        foreach (var p in catalogo.Productos.Select(p => p.Producto))
        {
            var stock = 0;

            foreach (var m in porProducto[p.Id])
            {
                stock += m.Cantidad;
                Assert.Equal(stock, m.StockResultante);
                Assert.True(stock >= 0);
            }

            Assert.Equal(stock, p.StockActual);
        }
    }

    [Fact]
    public void Cada_venta_cuadra_con_sus_lineas_y_con_el_inventario()
    {
        var (_, demo) = Simular();
        var salidas = demo.Movimientos
            .Where(m => m.Movimiento.Tipo == TipoMovimiento.Venta)
            .ToLookup(m => m.Venta!, m => -m.Movimiento.Cantidad);

        Assert.All(demo.Ventas, v =>
        {
            Assert.Equal(v.Detalles.Sum(d => d.Subtotal), v.Total);
            Assert.Equal(v.Detalles.Sum(d => d.Cantidad), salidas[v].Sum());
            Assert.Equal(v.FormaPago == FormaPago.Fiado, v.ClienteId != null);
            Assert.Equal(v.FormaPago == FormaPago.Efectivo, v.MontoRecibido >= v.Total);
        });
    }

    [Fact]
    public void El_efectivo_de_las_ventas_y_abonos_esta_en_la_caja()
    {
        var (_, demo) = Simular();
        var movimientos = demo.Cajas.SelectMany(c => c.Movimientos).ToLookup(m => m.Tipo, m => m.Monto);

        var ventas = demo.Ventas.Where(v => v.FormaPago == FormaPago.Efectivo).ToList();
        var abonos = demo.Abonos.Where(a => a.FormaPago == FormaPago.Efectivo).ToList();
        var anulado = ventas.Where(v => v.FechaAnulacion != null).Sum(v => v.Total)
            + abonos.Where(a => a.FechaAnulacion != null).Sum(a => a.Monto);

        Assert.Equal(ventas.Sum(v => v.Total), movimientos[TipoMovimientoCaja.Venta].Sum());
        Assert.Equal(abonos.Sum(a => a.Monto), movimientos[TipoMovimientoCaja.Abono].Sum());
        Assert.Equal(-anulado, movimientos[TipoMovimientoCaja.Anulacion].Sum());

        // Solo la última queda abierta, y ningún movimiento cae fuera de su turno
        Assert.Null(demo.Cajas.Last().FechaCierre);
        Assert.All(demo.Cajas.SkipLast(1), c => Assert.NotNull(c.FechaCierre));
        Assert.All(demo.Cajas, c => Assert.All(c.Movimientos,
            m => Assert.InRange(m.Fecha, c.FechaApertura, c.FechaCierre ?? Ahora)));
    }

    [Fact]
    public void Ningun_cliente_debe_menos_de_cero_ni_mas_de_su_limite()
    {
        var (catalogo, demo) = Simular();

        foreach (var cliente in catalogo.Clientes)
        {
            var fiado = demo.Ventas.Where(v => v.ClienteId == cliente.Id && v.FechaAnulacion == null).Sum(v => v.Total);
            var abonado = demo.Abonos.Where(a => a.ClienteId == cliente.Id && a.FechaAnulacion == null).Sum(a => a.Monto);

            Assert.InRange(fiado - abonado, 0, cliente.LimiteCredito ?? decimal.MaxValue);
        }

        Assert.Contains(demo.Abonos, a => a.FechaAnulacion == null);
    }

    [Fact]
    public void Los_numeros_y_comprobantes_van_seguidos()
    {
        var (_, demo) = Simular();

        Assert.Equal(Enumerable.Range(1, demo.Ventas.Count), demo.Ventas.Select(v => v.Numero));
        Assert.Equal(Enumerable.Range(1, demo.Compras.Count), demo.Compras.Select(c => c.Numero));

        foreach (var secuencia in new[] { demo.Consumo, demo.CreditoFiscal })
        {
            Assert.Equal(
                Enumerable.Range(1, secuencia.Siguiente - 1).Select(n => secuencia.Tipo.FormarNcf(n)),
                demo.Ventas.Where(v => v.TipoComprobante == secuencia.Tipo).Select(v => v.Ncf));
        }
    }

    [Theory]
    [InlineData(2)]     // las 10 de la noche
    [InlineData(6)]     // las 2 de la madrugada, con la tienda cerrada
    [InlineData(19)]    // las 3 de la tarde
    public void Todo_va_en_orden_en_UTC_y_nada_ocurre_en_el_futuro(int horaUtc)
    {
        var ahora = new DateTime(2026, 12, 29, horaUtc, 0, 0, DateTimeKind.Utc);
        var (_, demo) = Simular(ahora);

        var fechas = demo.Movimientos.Select(m => m.Movimiento.Fecha).ToList();

        Assert.Equal(fechas.Order(), fechas);
        Assert.True(fechas.Last() <= ahora);
        Assert.All(fechas, f => Assert.Equal(DateTimeKind.Utc, f.Kind));
        Assert.Single(demo.Cajas, c => c.FechaCierre == null);
    }

    // La tienda pequeña de cada visitante sale del mismo simulador
    [Fact]
    public void Tambien_sirve_para_una_tienda_pequena()
    {
        var (_, demo) = Simular(dias: 30, ventasPorDia: 40);

        Assert.InRange(demo.Ventas.Count, 900, 2_000);
        Assert.Single(demo.Cajas, c => c.FechaCierre == null);
    }

    [Fact]
    public void La_misma_fecha_da_los_mismos_datos_y_son_muchos()
    {
        var (_, uno) = Simular();
        var (_, dos) = Simular();

        Assert.True(uno.Ventas.Count > 15_000);
        Assert.Equal(uno.Ventas.Select(v => v.Total), dos.Ventas.Select(v => v.Total));
    }
}