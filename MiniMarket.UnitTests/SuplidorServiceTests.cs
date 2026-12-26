using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Models;
using MiniMarket.Domain.Entities;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Services;

namespace MiniMarket.UnitTests
{
    public class SuplidorServiceTests
    {
        private AppDbContext CrearContexto(string baseDatos, int? tiendaId)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(baseDatos)
                .Options;

            return new AppDbContext(options, new FakeTenant { TiendaId = tiendaId });
        }

        [Fact]
        public async Task No_permite_nombres_duplicados()
        {
            var db = Guid.NewGuid().ToString();

            using var ctx = CrearContexto(db, 1);
            var servicio = new SuplidorService(ctx);

            var primero = await servicio.CrearAsync(new SuplidorGuardarDto { Nombre = "Distribuidora Caribe" });
            var segundo = await servicio.CrearAsync(new SuplidorGuardarDto { Nombre = "Distribuidora Caribe" });

            Assert.True(primero.Exitoso);
            Assert.False(segundo.Exitoso);
            Assert.Single(ctx.Suplidores.ToList());
        }

        [Fact]
        public async Task Otra_tienda_no_puede_editar()
        {
            var db = Guid.NewGuid().ToString();
            int id;

            using (var ctx1 = CrearContexto(db, 1))
            {
                await new SuplidorService(ctx1).CrearAsync(new SuplidorGuardarDto { Nombre = "Distribuidora Caribe" });
                id = ctx1.Suplidores.Single().Id;
            }

            using (var ctx2 = CrearContexto(db, 2))
            {
                var resultado = await new SuplidorService(ctx2)
                    .ActualizarAsync(id, new SuplidorGuardarDto { Nombre = "Hackeado" });

                Assert.False(resultado.Exitoso);
            }

            using (var lectura = CrearContexto(db, 1))
            {
                Assert.Equal("Distribuidora Caribe", lectura.Suplidores.Single().Nombre);
            }
        }

        [Fact]
        public async Task No_elimina_suplidor_con_compras()
        {
            var db = Guid.NewGuid().ToString();

            using var ctx = CrearContexto(db, 1);
            var servicio = new SuplidorService(ctx);

            // 1. Crear el suplidor y leer su Id
            await servicio.CrearAsync(new SuplidorGuardarDto { Nombre = "Distribuidora Caribe" });
            var id = ctx.Suplidores.Single().Id;

            // 2. Registrarle una compra
            ctx.Compras.Add(new Compra
            {
                Numero = 1,
                Fecha = DateTime.UtcNow,
                Total = 100,
                SuplidorId = id,
                UsuarioId = "usuario-1"
            });
            await ctx.SaveChangesAsync();

            // 3. Intentar eliminarlo
            var resultado = await servicio.EliminarAsync(id);

            Assert.False(resultado.Exitoso);
            Assert.Single(ctx.Suplidores.ToList());
        }

        [Fact]
        public async Task Elimina_suplidor_sin_compras()
        {
            var db = Guid.NewGuid().ToString();

            using var ctx = CrearContexto(db, 1);
            var servicio = new SuplidorService(ctx);

            await servicio.CrearAsync(new SuplidorGuardarDto { Nombre = "Colmado Don Pepe" });
            var id = ctx.Suplidores.Single().Id;

            var resultado = await servicio.EliminarAsync(id);

            Assert.True(resultado.Exitoso);
            Assert.Empty(ctx.Suplidores.ToList());
        }
    }
}
