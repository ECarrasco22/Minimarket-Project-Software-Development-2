using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Domain.Entities;
using MiniMarket.Infrastructure.Identity;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Services;

namespace MiniMarket.UnitTests;

public class DemoServiceTests
{
    // Igual que en la aplicación, con la base en memoria y sin nadie en sesión
    private static async Task<ServiceProvider> CrearServiciosAsync()
    {
        var baseDatos = Guid.NewGuid().ToString();
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddSingleton<FakeTenant>();
        services.AddScoped<ICurrentTenant>(s => s.GetRequiredService<FakeTenant>());
        services.AddDbContext<AppDbContext>(o => o
            .UseInMemoryDatabase(baseDatos)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddScoped<IDemoService, DemoService>();

        var servicios = services.BuildServiceProvider();
        using var scope = servicios.CreateScope();
        await RoleSeeder.SeedAsync(scope.ServiceProvider);
        return servicios;
    }

    // Crea una demo y devuelve su Admin. Cada llamada es otro visitante
    private static async Task<ApplicationUser> CrearDemoAsync(ServiceProvider servicios)
    {
        using var scope = servicios.CreateScope();
        var resultado = await scope.ServiceProvider.GetRequiredService<IDemoService>().CrearAsync();
        Assert.True(resultado.Exitoso);

        var usuario = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .SingleAsync(u => u.Id == resultado.UsuarioId);
        return usuario;
    }

    [Fact]
    public async Task El_visitante_es_admin_de_su_tienda_y_no_tiene_contrasena()
    {
        await using var servicios = await CrearServiciosAsync();
        var usuario = await CrearDemoAsync(servicios);

        using var scope = servicios.CreateScope();
        var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var tienda = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tiendas.SingleAsync();

        Assert.True(tienda.EsDemo);
        Assert.Equal(tienda.Id, usuario.TiendaId);
        Assert.True(await usuarios.IsInRoleAsync((await usuarios.FindByIdAsync(usuario.Id))!, Roles.Admin));
        Assert.Null(usuario.PasswordHash);
    }

    [Fact]
    public async Task Cada_visitante_recibe_su_propia_tienda()
    {
        await using var servicios = await CrearServiciosAsync();
        var uno = await CrearDemoAsync(servicios);
        var dos = await CrearDemoAsync(servicios);

        Assert.NotEqual(uno.TiendaId, dos.TiendaId);

        servicios.GetRequiredService<FakeTenant>().TiendaId = uno.TiendaId;
        using var scope = servicios.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.NotEmpty(await db.Productos.ToListAsync());
        Assert.All(await db.Ventas.ToListAsync(), v => Assert.Equal(uno.TiendaId, v.TiendaId));
    }

    [Fact]
    public async Task Hay_un_tope_de_tiendas_de_ejemplo()
    {
        await using var servicios = await CrearServiciosAsync();

        using var scope = servicios.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Tiendas.AddRange(Enumerable.Range(0, 150).Select(_ => new Tienda { Nombre = "Demo", EsDemo = true }));
        await db.SaveChangesAsync();

        var resultado = await scope.ServiceProvider.GetRequiredService<IDemoService>().CrearAsync();

        Assert.False(resultado.Exitoso);
        Assert.Equal(150, await db.Tiendas.CountAsync());
    }
}