using Sitio.Application.Common;

namespace Sitio.AdminApi.Security;

/// <summary>
/// SEC-009: la sucursal del usuario HTTP actual. Los claims se regeneran desde la BD en cada
/// petición (SEC-008), así que no se pueden manipular. Administrador o sin sesión → sin filtro
/// (todo /api/admin exige sesión).
/// </summary>
public sealed class FiltroSucursalHttp(IHttpContextAccessor accessor) : IFiltroSucursal
{
    public Guid? SucursalId
    {
        get
        {
            var user = accessor.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true || user.HasClaim(ClaimsSitio.EsAdministrador, "true"))
            {
                return null;
            }

            // Sin claim de sucursal un usuario no Administrador no ve nada (Guid.Empty no existe).
            return Guid.TryParse(user.FindFirst(ClaimsSitio.SucursalId)?.Value, out var id) ? id : Guid.Empty;
        }
    }
}
