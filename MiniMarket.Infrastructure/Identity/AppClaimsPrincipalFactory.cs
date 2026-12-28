using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MiniMarket.Application.Constants;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Infrastructure.Identity;

public class AppClaimsPrincipalFactory
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>
{
    private readonly AppDbContext _context;

    public AppClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IOptions<IdentityOptions> options,
        AppDbContext context)
        : base(userManager, roleManager, options)
    {
        _context = context;
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(AppClaims.TiendaId, user.TiendaId.ToString()));

        // Solo para mostrarlos en el encabezado
        var tienda = await _context.Tiendas
            .Where(t => t.Id == user.TiendaId)
            .Select(t => t.Nombre)
            .FirstOrDefaultAsync();

        identity.AddClaim(new Claim(AppClaims.TiendaNombre, tienda ?? "MiniMarket"));
        identity.AddClaim(new Claim(AppClaims.UsuarioNombre, user.Nombre));

        return identity;
    }
}