using Sitio.Application.Common;

namespace Sitio.AdminApi.Security;

/// <summary>Usuario autenticado de la petición HTTP actual; <c>null</c> si es anónima.</summary>
public sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string? UserName
    {
        get
        {
            var identity = accessor.HttpContext?.User.Identity;
            return identity?.IsAuthenticated == true ? identity.Name : null;
        }
    }
}
