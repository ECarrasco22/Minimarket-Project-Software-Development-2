using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Interfaces;
using MiniMarket.Domain.Entities;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.UnitTests;

class FakeTenant : ICurrentTenant
{
    public int? TiendaId { get; set; }
}

public class TenantTests
{
    private AppDbContext CrearContexto(string baseDatos, int? tiendaId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(baseDatos)
            .Options;

        return new AppDbContext(options, new FakeTenant { TiendaId = tiendaId });
    }

    // Aquí van las 3 pruebas
    //Prueba 1: Cada tienda solo ve sus productos
    [Fact]
    public void Cada_tienda_solo_ve_sus_productos()
    {
        var db = Guid.NewGuid().ToString();

        using (var ctx1 = CrearContexto(db, 1))
        {
            ctx1.Productos.Add(new Producto { Nombre = "Arroz" });
            ctx1.SaveChanges();
        }

        using (var ctx2 = CrearContexto(db, 2))
        {
            ctx2.Productos.Add(new Producto { Nombre = "Leche" });
            ctx2.SaveChanges();
        }

        using (var lectura1 = CrearContexto(db, 1))
        {
            var lista = lectura1.Productos.ToList();
            Assert.Single(lista);
            Assert.Equal("Arroz", lista[0].Nombre);
        }

        using (var lectura2 = CrearContexto(db, 2))
        {
            var lista = lectura2.Productos.ToList();
            Assert.Single(lista);
            Assert.Equal("Leche", lista[0].Nombre);
        }

        using (var sinTienda = CrearContexto(db, null))
        {
            Assert.Empty(sinTienda.Productos.ToList());
        }
    }

    // Prueba 2: Cada tienda se asigna sola

    [Fact]
    public void Se_asigna_la_tienda_al_guardar()
    {
        var db = Guid.NewGuid().ToString();
        var producto = new Producto { Nombre = "Pan" };

        using (var ctx7 = CrearContexto(db, 7))
        {
            ctx7.Productos.Add(producto);
            ctx7.SaveChanges();
        }

        using (var lectura = CrearContexto(db, 7))
        {
            Assert.Single(lectura.Productos.ToList());
        }

        Assert.Equal(7, producto.TiendaId);
    }

    // Prueba 3: No se puede guardar sin tienda

    [Fact]
    public void No_se_puede_guardar_sin_tienda()
    {
        var db = Guid.NewGuid().ToString();
        

        using (var ctxSinTienda = CrearContexto(db, null))
        {
            var producto = new Producto { Nombre = "Sal" };
            ctxSinTienda.Productos.Add(producto);
            Assert.Throws<InvalidOperationException>(() => ctxSinTienda.SaveChanges());
        }
    }
}