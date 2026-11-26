using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Sitio.Infrastructure.Identity;

namespace Sitio.AdminApi.Security;

/// <summary>
/// SEC-008/SEC-010: en cada petición la sesión se valida contra la BD. El "security stamp" del
/// usuario cambia al desactivarlo, cambiar su rol, sus permisos, su contraseña o su MFA; si la cookie
/// trae uno viejo, la sesión se cierra (401). Si es válido, los claims (rol, sucursal, permisos) se
/// regeneran desde la BD, así que un claim manipulado o desactualizado nunca concede acceso.
/// </summary>
/// <remarks>
/// <c>ValidationInterval = 0</c>: sin caché. Es una consulta por petición, aceptable para un admin con
/// pocos usuarios, y hace que un cambio surta efecto en la siguiente petición (SEC-008 permite hasta 30 s).
/// </remarks>
public sealed class ValidadorSesion(
    IOptions<SecurityStampValidatorOptions> options,
    SignInManager<Usuario> signInManager,
    ILoggerFactory logger)
    : SecurityStampValidator<Usuario>(options, signInManager, logger)
{
    protected override async Task<Usuario?> VerifySecurityStamp(ClaimsPrincipal? principal)
    {
        var usuario = await base.VerifySecurityStamp(principal).ConfigureAwait(false);
        return usuario is { Activo: true } ? usuario : null;
    }
}

/// <summary>
/// SEC-006: MFA obligatorio para el Administrador, **apagado por defecto** (D-56: MFA es opcional).
/// Si se enciende con <c>Auth:MfaObligatorioAdministrador=true</c>, mientras el Administrador no lo
/// active su sesión solo sirve para enrolarlo (y para cambiar contraseña, consultar su sesión o
/// salir): lo demás responde 403 <c>mfa_obligatorio</c>.
/// </summary>
public static class MfaObligatorio
{
    public const string Claim = "mfa_pendiente";
    public const string Codigo = "mfa_obligatorio";

    private static readonly string[] Permitidas =
    [
        "/api/admin/auth/mfa/enrolar", "/api/admin/auth/mfa/verificar", "/api/admin/auth/me",
        "/api/admin/auth/csrf", "/api/admin/auth/logout", "/api/admin/auth/change-password",
    ];

    public static IApplicationBuilder UseMfaObligatorio(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var path = context.Request.Path.Value ?? "";
        if (context.User.HasClaim(Claim, "true")
            && path.StartsWith(Errors.AdminEndpoints.Prefix + "/", StringComparison.Ordinal)
            && !Permitidas.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            await Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Activa la verificación en dos pasos.",
                detail: "El Administrador necesita verificación en dos pasos (MFA) para continuar.",
                extensions: new Dictionary<string, object?> { ["code"] = Codigo }).ExecuteAsync(context).ConfigureAwait(false);
            return;
        }

        await next(context).ConfigureAwait(false);
    });
}
