using MiniMarket.Application.Constants;
using MiniMarket.Application.Interfaces;


namespace MiniMarket.Web.Services
{
    public class CurrentTenant : ICurrentTenant
    {
        private readonly IHttpContextAccessor _accessor;

        public CurrentTenant(IHttpContextAccessor accessor)
        {
            _accessor = accessor;
        }
        public int? TiendaId
        {
            get
            {
                var valor = _accessor.HttpContext?.User.FindFirst(AppClaims.TiendaId)?.Value;
                return int.TryParse(valor, out var id) ? id : null;
            }
        }
    }
}
