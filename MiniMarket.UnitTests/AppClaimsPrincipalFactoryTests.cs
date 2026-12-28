using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;
using MiniMarket.Infrastructure.Identity;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.UnitTests;

public class AppClaimsPrincipalFactoryTests
{
    // Arma Identity igual que la aplicación, pero con la base de datos en memoria
    private static ServiceProvider CrearServicios()
    {
        var baseDatos = Guid.NewGuid().ToString();
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddScoped<ICurrentTenant>(_ => new FakeTenant());
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(baseDatos));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>();

        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task El_usuario_lleva_el_nombre_de_su_tienda_y_no_el_de_otra()
    {
        using var servicios = CrearServicios();
        using var scope = servicios.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var otra = new Tienda { Nombre = "Colmado Ajeno" };
        var mia = new Tienda { Nombre = "Colmado La Esquina" };
        ctx.Tiendas.AddRange(otra, mia);
        await ctx.SaveChangesAsync();

        var usuario = new ApplicationUser
        {
            UserName = "ana@prueba.com",
            Email = "ana@prueba.com",
            Nombre = "Ana Pérez",
            TiendaId = mia.Id
        };
        await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().CreateAsync(usuario);

        var factory = scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();
        var principal = await factory.CreateAsync(usuario);

        Assert.Equal(mia.Id.ToString(), principal.FindFirst(AppClaims.TiendaId)?.Value);
        Assert.Equal("Colmado La Esquina", principal.FindFirst(AppClaims.TiendaNombre)?.Value);
        Assert.Equal("Ana Pérez", principal.FindFirst(AppClaims.UsuarioNombre)?.Value);
    }
}