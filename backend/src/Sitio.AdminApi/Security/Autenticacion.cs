using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sitio.Domain.Seguridad;
using Sitio.Infrastructure.Identity;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Security;

/// <summary>Ajustes de sesión (sección <c>Auth</c> de la configuración).</summary>
public sealed class OpcionesSesion
{
    public const string Seccion = "Auth";

    /// <summary>Minutos sin actividad antes de cerrar la sesión (expiración deslizante). SEC-001: 30.</summary>
    public int SesionMinutos { get; set; } = 30;

    /// <summary>Intentos de login por minuto por IP antes de responder 429. SEC-002: 10.</summary>
    public int LoginPorMinuto { get; set; } = 10;

    /// <summary>
    /// SEC-006 (D-56): MFA es opcional; cada usuario lo activa en "Seguridad de mi cuenta". Con <c>true</c>,
    /// el Administrador sin MFA solo puede enrolarse (queda listo para volverlo obligatorio sin cambiar código).
    /// </summary>
    public bool MfaObligatorioAdministrador { get; set; }
}

/// <summary>Claims propios que agrega el login.</summary>
public static class ClaimsSitio
{
    public const string Permiso = "permiso";
    public const string Rol = "rol";
    public const string SucursalId = "sucursal_id";
    public const string EsAdministrador = "es_administrador";
}

/// <summary>
/// SEC-001: ASP.NET Identity (solo usuarios) con cookie de sesión segura. La API es para una SPA:
/// sin sesión responde 401 y sin permiso 403 (nunca redirige a una página de login).
/// </summary>
public static class Autenticacion
{
    public const string PoliticaLogin = "login";

    public static IServiceCollection AddSitioAutenticacion(this IServiceCollection services, IConfiguration configuration)
    {
        var opciones = configuration.GetSection(OpcionesSesion.Seccion).Get<OpcionesSesion>() ?? new OpcionesSesion();
        services.Configure<OpcionesSesion>(configuration.GetSection(OpcionesSesion.Seccion));

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.AddIdentityCore<Usuario>(o =>
            {
                o.User.RequireUniqueEmail = true;
                // SEC-002: 5 fallos seguidos → bloqueo de 15 minutos.
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;
                // SEC-003: 10+ caracteres con al menos un número (la letra la exige ValidadorContrasenaConLetra).
                o.Password.RequiredLength = 10;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
            })
            .AddSignInManager()
            .AddDefaultTokenProviders() // SEC-005: TOTP (autenticador) y códigos de recuperación
            .AddPasswordValidator<ValidadorContrasenaConLetra>()
            .AddErrorDescriber<ErroresIdentityEnEspanol>()
            .AddClaimsPrincipalFactory<FabricaClaimsUsuario>()
            .AddEntityFrameworkStores<SitioDbContext>();

        // SEC-008/SEC-010: la sesión se revalida contra la BD en cada petición (sin caché).
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
        services.AddScoped<ISecurityStampValidator, ValidadorSesion>();

        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = "sitio.sesion";
            o.Cookie.HttpOnly = true;
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.ExpireTimeSpan = TimeSpan.FromMinutes(opciones.SesionMinutos);
            o.SlidingExpiration = true;
            // Solo estos dos: reemplazar Events completo borraría OnValidatePrincipal, que Identity conecta
            // al validador del security stamp (SEC-008).
            o.Events.OnRedirectToLogin = c => Responder(c.Response, StatusCodes.Status401Unauthorized);
            o.Events.OnRedirectToAccessDenied = c => Responder(c.Response, StatusCodes.Status403Forbidden);
        });

        // SEC-007: políticas "permiso:x" creadas al vuelo; la tabla de PermisosPorRuta decide cuál pide cada ruta.
        services.AddAuthorization();
        services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, ProveedorPoliticasPermiso>();

        // SEC-002: límite de intentos de login por IP (además del bloqueo por usuario).
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(PoliticaLogin, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = opciones.LoginPorMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });

        return services;
    }

    private static Task Responder(HttpResponse response, int status)
    {
        response.StatusCode = status;
        return Task.CompletedTask;
    }
}

/// <summary>
/// Claims de la sesión: rol, si es Administrador, su sucursal y sus permisos (el Administrador
/// tiene todos). SEC-008 los revalidará contra la BD en cada petición.
/// </summary>
public sealed class FabricaClaimsUsuario(UserManager<Usuario> users, IOptions<IdentityOptions> options, SitioDbContext db, IOptions<OpcionesSesion> sesion)
    : UserClaimsPrincipalFactory<Usuario>(users, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(Usuario user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var identity = await base.GenerateClaimsAsync(user).ConfigureAwait(false);
        var rol = await db.Roles.AsNoTracking().SingleAsync(r => r.Id == user.RolId).ConfigureAwait(false);
        var permisos = rol.EsSistema
            ? Permisos.Todos.Select(p => p.Clave).ToList()
            : await db.RolPermisos.AsNoTracking().Where(rp => rp.RolId == rol.Id).Select(rp => rp.Permiso).ToListAsync().ConfigureAwait(false);

        identity.AddClaim(new Claim(ClaimsSitio.Rol, rol.Nombre));
        identity.AddClaim(new Claim(ClaimsSitio.EsAdministrador, rol.EsSistema ? "true" : "false"));
        if (user.SucursalId is { } sucursal)
        {
            identity.AddClaim(new Claim(ClaimsSitio.SucursalId, sucursal.ToString()));
        }

        identity.AddClaims(permisos.Select(p => new Claim(ClaimsSitio.Permiso, p)));
        if (rol.EsSistema && !user.TwoFactorEnabled && sesion.Value.MfaObligatorioAdministrador)
        {
            identity.AddClaim(new Claim(MfaObligatorio.Claim, "true"));
        }

        if (user.DebeCambiarContrasena)
        {
            identity.AddClaim(new Claim(ContrasenaTemporal.Claim, "true"));
        }
        return identity;
    }
}
