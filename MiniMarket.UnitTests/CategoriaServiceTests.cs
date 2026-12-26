using Microsoft.EntityFrameworkCore;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Services;
using MiniMarket.Domain.Entities;

namespace MiniMarket.UnitTests;

public class CategoriaServiceTests
{
    private AppDbContext CrearContexto(string baseDatos, int? tiendaId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(baseDatos)
            .Options;

        return new AppDbContext(options, new FakeTenant { TiendaId = tiendaId });
    }

    // Prueba 1: no se permiten nombres duplicados en la misma tienda
    [Fact]
    public async Task No_permite_nombres_duplicados()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var servicio = new CategoriaService(ctx);

        var primera = await servicio.CrearAsync("Bebidas");
        var segunda = await servicio.CrearAsync("Bebidas");

        Assert.True(primera.Exitoso);
        Assert.False(segunda.Exitoso);
    }

    // Prueba 2: otra tienda no puede editar una categoría ajena
    [Fact]
    public async Task Otra_tienda_no_puede_editar()
    {
        var db = Guid.NewGuid().ToString();
        int id;

        // La tienda 1 crea la categoría
        using (var ctx1 = CrearContexto(db, 1))
        {
            var servicio1 = new CategoriaService(ctx1);
            await servicio1.CrearAsync("Bebidas");
            id = ctx1.Categorias.Single().Id;
        }

        // La tienda 2 intenta editarla
        using (var ctx2 = CrearContexto(db, 2))
        {
            var servicio2 = new CategoriaService(ctx2);
            var resultado = await servicio2.ActualizarAsync(id, "Hackeada");

            Assert.False(resultado.Exitoso);
        }

        // La categoría de la tienda 1 sigue intacta
        using (var lectura = CrearContexto(db, 1))
        {
            Assert.Equal("Bebidas", lectura.Categorias.Single().Nombre);
        }
    }

    [Fact]
    public async Task No_elimina_categoria_con_productos()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var servicio = new CategoriaService(ctx);

        // 1. Crear la categoría y leer su Id
        await servicio.CrearAsync("Bebidas");
        var id = ctx.Categorias.Single().Id;

        // 2. Agregarle un producto
        ctx.Productos.Add(new Producto { Nombre = "Agua", CategoriaId = id });
        await ctx.SaveChangesAsync();

        // 3. Intentar eliminarla
        var resultado = await servicio.EliminarAsync(id);

        // 4. Debe fallar, y la categoría debe seguir existiendo
        Assert.False(resultado.Exitoso);
        Assert.Single(ctx.Categorias.ToList());
    }

    [Fact]
    public async Task Elimina_categoria_sin_productos()
    {
        var db = Guid.NewGuid().ToString();

        using var ctx = CrearContexto(db, 1);
        var servicio = new CategoriaService(ctx);

        // 1. Crear la categoría "Snacks" y leer su Id
        await servicio.CrearAsync("Snacks");
        var id = ctx.Categorias.Single().Id;

        // 2. Llamar al servicio para eliminarla (sin agregar productos)
        var resultado = await servicio.EliminarAsync(id);

        // 3. Debe tener éxito, y la categoría debe eliminarse
        Assert.True(resultado.Exitoso);
        Assert.Empty(ctx.Categorias.ToList());
    }
}