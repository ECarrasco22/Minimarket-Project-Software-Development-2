using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Enums;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Services;

namespace MiniMarket.UnitTests
{
    public class ProductoServiceTests
    {
        private AppDbContext CrearContexto(string baseDatos, int? tiendaId)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(baseDatos)
                .Options;

            return new AppDbContext(options, new FakeTenant { TiendaId = tiendaId });
        }

        [Fact]
        public async Task No_permite_categoria_de_otra_tienda()
        {
            var db = Guid.NewGuid().ToString();
            int categoriaId;

            using (var ctx1 = CrearContexto(db, 1))
            {
                await new CategoriaService(ctx1).CrearAsync("Bebidas");
                categoriaId = ctx1.Categorias.Single().Id;
            }

            using (var ctx2 = CrearContexto(db, 2))
            {
                var servicio = new ProductoService(ctx2);
                var datos = new ProductoGuardarDto
                {
                    Nombre = "Agua",
                    PrecioVenta = 25,
                    CostoCompra = 15,
                    CategoriaId = categoriaId
                };

                var resultado = await servicio.CrearAsync(datos, "usuario-2");

                Assert.False(resultado.Exitoso);
            }
        }

        [Fact]
        public async Task Crea_movimiento_de_stock_incial()
        {
            var db = Guid.NewGuid().ToString();

            using var ctx = CrearContexto(db, 1);
            var servicio = new ProductoService(ctx);

            // 1. Preparar: datos del producto, con stock inicial de 10
            var datos = new ProductoGuardarDto
            {
                Nombre = "Arroz",
                PrecioVenta = 45,
                CostoCompra = 32,
                StockInicial = 10
            };

            // 2. Ejecutar
            var resultado = await servicio.CrearAsync(datos, "usuario-1");

            // 3. Comprobar
            Assert.True(resultado.Exitoso);

            var producto = ctx.Productos.Single();
            Assert.Equal(10, producto.StockActual);

            var movimiento = ctx.MovimientosInventario.Single();
            Assert.Equal(TipoMovimiento.Ajuste, movimiento.Tipo);
            Assert.Equal(10, movimiento.Cantidad);
            Assert.Equal(10, movimiento.StockResultante);
            Assert.Equal("Stock inicial", movimiento.Motivo);
            Assert.Equal("usuario-1", movimiento.UsuarioId);
            Assert.Equal(producto.Id, movimiento.ProductoId);


        }

        [Fact]
        public async Task Codigos_duplicados_fallan_pero_vacios_no()
        {
            var db = Guid.NewGuid().ToString();

            using var ctx = CrearContexto(db, 1);
            var servicio = new ProductoService(ctx);

            // 1. Dos productos con el MISMO código
            var primero = await servicio.CrearAsync(new ProductoGuardarDto
            {
                Codigo = "ARR-001",
                Nombre = "Arroz",
                PrecioVenta = 45,
                CostoCompra = 32
            }, "usuario-1");

            var segundo = await servicio.CrearAsync(new ProductoGuardarDto
            {
                Codigo = "ARR-001",
                Nombre = "Arroz integral",
                PrecioVenta = 50,
                CostoCompra = 35
            }, "usuario-1");

            Assert.True(primero.Exitoso);
            Assert.False(segundo.Exitoso);

            // 2. Dos productos SIN código (uno vacío y otro con espacios)
            var sinCodigo1 = await servicio.CrearAsync(new ProductoGuardarDto
            {
                Codigo = "",
                Nombre = "Sal",
                PrecioVenta = 20,
                CostoCompra = 10
            }, "usuario-1");

            var sinCodigo2 = await servicio.CrearAsync(new ProductoGuardarDto
            {
                Codigo = "   ",
                Nombre = "Azúcar",
                PrecioVenta = 30,
                CostoCompra = 18
            }, "usuario-1");

            Assert.True(sinCodigo1.Exitoso);
            Assert.True(sinCodigo2.Exitoso);

            // 3. Solo se guardaron 3: el duplicado no entró
            Assert.Equal(3, ctx.Productos.Count());
        }

        [Fact]
        public async Task Precio_debe_ser_mayor_que_cero()
        {
            var db = Guid.NewGuid().ToString();

            using var ctx = CrearContexto(db, 1);
            var servicio = new ProductoService(ctx);

            var datos = new ProductoGuardarDto
            {
                Nombre = "Arroz",
                PrecioVenta = 0,
                CostoCompra = 32
            };

            var resultado = await servicio.CrearAsync(datos, "usuario-1");

            Assert.False(resultado.Exitoso);
            Assert.Contains("precio de venta", resultado.Errores[0]);
            Assert.Empty(ctx.Productos.ToList());
        }

        [Fact]
        public async Task Editar_no_cambia_el_stock()
        {
            var db = Guid.NewGuid().ToString();
            int id;

            // 1. Crear el producto con stock 10
            using (var ctx = CrearContexto(db, 1))
            {
                var servicio = new ProductoService(ctx);

                await servicio.CrearAsync(new ProductoGuardarDto
                {
                    Nombre = "Arroz",
                    PrecioVenta = 45,
                    CostoCompra = 32,
                    StockInicial = 10
                }, "usuario-1");

                id = ctx.Productos.Single().Id;
            }

            // 2. Editarlo, intentando colar un stock de 99
            using (var ctx = CrearContexto(db, 1))
            {
                var servicio = new ProductoService(ctx);

                var resultado = await servicio.ActualizarAsync(id, new ProductoGuardarDto
                {
                    Nombre = "Arroz premium",
                    PrecioVenta = 50,
                    CostoCompra = 35,
                    StockInicial = 99,
                    StockMinimo = 8
                });

                Assert.True(resultado.Exitoso);
            }

            // 3. Leer con un contexto NUEVO para ver lo que quedó en la base
            using (var lectura = CrearContexto(db, 1))
            {
                var producto = lectura.Productos.Single();

                Assert.Equal(10, producto.StockActual);
                Assert.Equal("Arroz premium", producto.Nombre);
                Assert.Equal(50, producto.PrecioVenta);
                Assert.Equal(8, producto.StockMinimo);
            }
        }
    }
}
