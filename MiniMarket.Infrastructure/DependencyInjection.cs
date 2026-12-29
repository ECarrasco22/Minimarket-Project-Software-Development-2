using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MiniMarket.Infrastructure.Identity;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Application.Interfaces;
using MiniMarket.Infrastructure.Services;

namespace MiniMarket.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            // A) DbContext
            services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

            // Las llaves de las cookies van en la base de datos: el servidor de internet
            // se apaga cuando nadie lo usa y pierde sus archivos
            services.AddDataProtection()
                .SetApplicationName("Colmify")
                .PersistKeysToDbContext<AppDbContext>();


            // B) Identity
            services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.Password.RequiredLength = 6;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireDigit = false;
                options.User.RequireUniqueEmail = true;

                // Después de 5 contraseñas malas, la cuenta espera 5 minutos
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
             .AddEntityFrameworkStores<AppDbContext>()
             .AddDefaultTokenProviders()
             .AddErrorDescriber<SpanishIdentityErrorDescriber>()
             .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>();
            services.AddScoped<IRegistroTiendaService, RegistroTiendaService>();
            services.AddScoped<IDemoService, DemoService>();
            services.AddScoped<IUsuarioService, UsuarioService>();
            services.AddScoped<ICategoriaService, CategoriaService>();
            services.AddScoped<IProductoService, ProductoService>();
            services.AddScoped<ISuplidorService, SuplidorService>();
            services.AddScoped<IVentaService, VentaService>();
            services.AddScoped<ICompraService, CompraService>();
            services.AddScoped<IInventarioService, InventarioService>();
            services.AddScoped<IPanelService, PanelService>();
            services.AddScoped<IClienteService, ClienteService>();
            services.AddScoped<ICajaService, CajaService>();
            services.AddScoped<IFacturacionService, FacturacionService>();
            services.AddScoped<IAnalisisService, AnalisisService>();

            return services;
        }
    }
}