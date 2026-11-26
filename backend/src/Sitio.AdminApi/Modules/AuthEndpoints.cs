using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Security;
using Sitio.Infrastructure.Identity;

namespace Sitio.AdminApi.Modules;

/// <summary><c>codigo</c>: TOTP de 6 dígitos si el usuario tiene MFA; o <c>codigoRecuperacion</c>.</summary>
public sealed record Login(string? Correo, string? Contrasena, string? Codigo = null, string? CodigoRecuperacion = null);

public sealed record CambiarContrasena(string? Actual, string? Nueva);

public sealed record VerificarMfa(string? Codigo);

public sealed record SesionResponse(
    Guid Id, string Nombre, string Correo, string Rol, bool EsAdministrador, Guid? SucursalId, string? SucursalNombre,
    bool DebeCambiarContrasena, bool MfaHabilitado, IReadOnlyList<string> Permisos);

public sealed record EnrolamientoMfa(string ClaveCompartida, string UriOtpauth);

/// <summary>
/// SEC-002 (login/logout), SEC-003 (cambio de contraseña temporal), SEC-005 (MFA TOTP) y SEC-012
/// (token CSRF). Cualquier falla de credenciales responde el mismo 401 con el mismo mensaje.
/// </summary>
public static class AuthEndpoints
{
    public const string MensajeFallo = "Correo o contraseña incorrectos, o la cuenta está bloqueada temporalmente.";
    public const string Emisor = "Sitio administrable";

    public static RouteGroupBuilder MapAuth(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        var auth = admin.MapGroup("/auth").WithTags("auth");

        auth.MapPost("/login", async Task<IResult> (Login cmd, HttpContext http, UserManager<Usuario> users, SignInManager<Usuario> signIn, IAntiforgery antiforgery) =>
        {
            var usuario = string.IsNullOrWhiteSpace(cmd.Correo) ? null : await users.FindByEmailAsync(cmd.Correo.Trim());
            if (usuario is null || !usuario.Activo || string.IsNullOrEmpty(cmd.Contrasena))
            {
                return Fallo();
            }

            var resultado = await signIn.CheckPasswordSignInAsync(usuario, cmd.Contrasena, lockoutOnFailure: true);
            if (!resultado.Succeeded)
            {
                return Fallo();
            }

            // SEC-005: con MFA, la contraseña sola no basta.
            if (usuario.TwoFactorEnabled && !await SegundoFactorValidoAsync(usuario, cmd, users))
            {
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status401Unauthorized,
                    title: "Falta el código de verificación.",
                    detail: "Escribe el código de 6 dígitos de tu app de autenticación (o un código de recuperación).",
                    extensions: new Dictionary<string, object?> { ["code"] = "mfa_requerido" });
            }

            usuario.UltimoAcceso = DateTime.UtcNow;
            await users.UpdateAsync(usuario);
            await IniciarSesionAsync(usuario, http, signIn, antiforgery);
            return TypedResults.Ok(await SesionAsync(usuario, signIn));
        })
        .AllowAnonymous()
        .RequireRateLimiting(Autenticacion.PoliticaLogin);

        auth.MapPost("/logout", async (SignInManager<Usuario> signIn) =>
        {
            await signIn.SignOutAsync();
            return TypedResults.NoContent();
        });

        auth.MapGet("/me", async Task<IResult> (ClaimsPrincipal principal, HttpContext http, UserManager<Usuario> users, SignInManager<Usuario> signIn, IAntiforgery antiforgery) =>
        {
            if (await users.GetUserAsync(principal) is not { Activo: true } usuario)
            {
                return TypedResults.Unauthorized();
            }

            Csrf.EmitirToken(http, antiforgery);
            return TypedResults.Ok(await SesionAsync(usuario, signIn));
        });

        // SEC-012: renueva el token CSRF de la sesión (p. ej. al recargar el admin).
        auth.MapGet("/csrf", (HttpContext http, IAntiforgery antiforgery) =>
        {
            Csrf.EmitirToken(http, antiforgery);
            return TypedResults.NoContent();
        });

        // SEC-003: cambiar la contraseña (obligatorio si es temporal). Renueva la sesión sin la marca.
        auth.MapPost("/change-password", async Task<IResult> (CambiarContrasena cmd, ClaimsPrincipal principal, HttpContext http,
            UserManager<Usuario> users, SignInManager<Usuario> signIn, IAntiforgery antiforgery) =>
        {
            if (await users.GetUserAsync(principal) is not { } usuario)
            {
                return TypedResults.Unauthorized();
            }

            var cambio = await users.ChangePasswordAsync(usuario, cmd.Actual ?? "", cmd.Nueva ?? "");
            if (!cambio.Succeeded)
            {
                var campo = cambio.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)) ? "actual" : "nueva";
                return TypedResults.ValidationProblem(
                    new Dictionary<string, string[]> { [campo] = [.. cambio.Errors.Select(e => e.Description)] },
                    title: "Hay datos por corregir.");
            }

            usuario.DebeCambiarContrasena = false;
            await users.UpdateAsync(usuario);
            await IniciarSesionAsync(usuario, http, signIn, antiforgery);
            return TypedResults.Ok(await SesionAsync(usuario, signIn));
        });

        // SEC-005: enrolamiento TOTP. Devuelve la clave y la URI otpauth para el código QR.
        auth.MapPost("/mfa/enrolar", async Task<IResult> (ClaimsPrincipal principal, HttpContext http, UserManager<Usuario> users,
            SignInManager<Usuario> signIn, IAntiforgery antiforgery) =>
        {
            if (await users.GetUserAsync(principal) is not { } usuario)
            {
                return TypedResults.Unauthorized();
            }

            // Cambiar la clave cambia el security stamp (SEC-008): se renueva la sesión para no perderla.
            await users.ResetAuthenticatorKeyAsync(usuario);
            await IniciarSesionAsync(usuario, http, signIn, antiforgery);
            var clave = await users.GetAuthenticatorKeyAsync(usuario) ?? "";
            var cuenta = Uri.EscapeDataString(usuario.Email ?? usuario.UserName ?? "");
            var emisor = Uri.EscapeDataString(Emisor);
            return TypedResults.Ok(new EnrolamientoMfa(
                clave,
                string.Create(CultureInfo.InvariantCulture, $"otpauth://totp/{emisor}:{cuenta}?secret={clave}&issuer={emisor}&digits=6")));
        });

        auth.MapPost("/mfa/verificar", async Task<IResult> (VerificarMfa cmd, ClaimsPrincipal principal, HttpContext http,
            UserManager<Usuario> users, SignInManager<Usuario> signIn, IAntiforgery antiforgery) =>
        {
            if (await users.GetUserAsync(principal) is not { } usuario)
            {
                return TypedResults.Unauthorized();
            }

            var codigo = (cmd.Codigo ?? "").Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
            if (!await users.VerifyTwoFactorTokenAsync(usuario, users.Options.Tokens.AuthenticatorTokenProvider, codigo))
            {
                return TypedResults.ValidationProblem(
                    new Dictionary<string, string[]> { ["codigo"] = ["El código no es correcto. Revisa la hora de tu teléfono e inténtalo de nuevo."] },
                    title: "Hay datos por corregir.");
            }

            await users.SetTwoFactorEnabledAsync(usuario, true);
            var recuperacion = await users.GenerateNewTwoFactorRecoveryCodesAsync(usuario, 10) ?? [];
            await IniciarSesionAsync(usuario, http, signIn, antiforgery);
            return TypedResults.Ok(new { habilitado = true, codigosRecuperacion = recuperacion });
        });

        return admin;
    }

    private static async Task<bool> SegundoFactorValidoAsync(Usuario usuario, Login cmd, UserManager<Usuario> users)
    {
        if (!string.IsNullOrWhiteSpace(cmd.Codigo))
        {
            var codigo = cmd.Codigo.Replace(" ", "", StringComparison.Ordinal);
            return await users.VerifyTwoFactorTokenAsync(usuario, users.Options.Tokens.AuthenticatorTokenProvider, codigo);
        }

        return !string.IsNullOrWhiteSpace(cmd.CodigoRecuperacion)
            && (await users.RedeemTwoFactorRecoveryCodeAsync(usuario, cmd.CodigoRecuperacion.Trim())).Succeeded;
    }

    /// <summary>Firma la cookie y emite el token CSRF ligado al nuevo usuario de la petición.</summary>
    private static async Task IniciarSesionAsync(Usuario usuario, HttpContext http, SignInManager<Usuario> signIn, IAntiforgery antiforgery)
    {
        await signIn.SignInAsync(usuario, isPersistent: false);
        http.User = await signIn.CreateUserPrincipalAsync(usuario);
        Csrf.EmitirToken(http, antiforgery);
    }

    private static ProblemHttpResult Fallo() => TypedResults.Problem(
        statusCode: StatusCodes.Status401Unauthorized, title: "No se pudo iniciar sesión.", detail: MensajeFallo);

    private static async Task<SesionResponse> SesionAsync(Usuario usuario, SignInManager<Usuario> signIn)
    {
        var principal = await signIn.CreateUserPrincipalAsync(usuario);
        return new SesionResponse(
            usuario.Id, usuario.Nombre, usuario.Email ?? "",
            principal.FindFirstValue(ClaimsSitio.Rol) ?? "",
            principal.FindFirstValue(ClaimsSitio.EsAdministrador) == "true",
            usuario.SucursalId,
            usuario.SucursalId is { } s
                ? signIn.Context.RequestServices.GetRequiredService<Sitio.Infrastructure.Persistence.SitioDbContext>()
                    .Sucursales.AsNoTracking().Where(x => x.Id == s).Select(x => x.Nombre).FirstOrDefault()
                : null,
            usuario.DebeCambiarContrasena,
            usuario.TwoFactorEnabled,
            [.. principal.FindAll(ClaimsSitio.Permiso).Select(c => c.Value)]);
    }
}
