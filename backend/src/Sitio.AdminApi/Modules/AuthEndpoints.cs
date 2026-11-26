using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Sitio.AdminApi.Security;
using Sitio.Infrastructure.Identity;

namespace Sitio.AdminApi.Modules;

public sealed record Login(string? Correo, string? Contrasena);

public sealed record SesionResponse(
    Guid Id, string Nombre, string Correo, string Rol, bool EsAdministrador, Guid? SucursalId, IReadOnlyList<string> Permisos);

/// <summary>
/// SEC-002: login y logout. Cualquier falla (correo que no existe, contraseña incorrecta, usuario
/// inactivo o bloqueado) responde el mismo 401 con el mismo mensaje: no revela si el correo existe.
/// 5 fallos seguidos bloquean 15 minutos; más de 10 intentos por minuto desde una IP → 429.
/// </summary>
public static class AuthEndpoints
{
    public const string MensajeFallo = "Correo o contraseña incorrectos, o la cuenta está bloqueada temporalmente.";

    public static RouteGroupBuilder MapAuth(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        var auth = admin.MapGroup("/auth").WithTags("auth");

        auth.MapPost("/login", async Task<IResult> (Login cmd, UserManager<Usuario> users, SignInManager<Usuario> signIn) =>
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

            await signIn.SignInAsync(usuario, isPersistent: false);
            return TypedResults.Ok(await SesionAsync(usuario, signIn));
        })
        .AllowAnonymous()
        .RequireRateLimiting(Autenticacion.PoliticaLogin);

        auth.MapPost("/logout", async (SignInManager<Usuario> signIn) =>
        {
            await signIn.SignOutAsync();
            return TypedResults.NoContent();
        });

        auth.MapGet("/me", async Task<IResult> (ClaimsPrincipal principal, UserManager<Usuario> users, SignInManager<Usuario> signIn) =>
            await users.GetUserAsync(principal) is { Activo: true } usuario
                ? TypedResults.Ok(await SesionAsync(usuario, signIn))
                : TypedResults.Unauthorized());

        return admin;
    }

    private static Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult Fallo() => TypedResults.Problem(
        statusCode: StatusCodes.Status401Unauthorized, title: "No se pudo iniciar sesión.", detail: MensajeFallo);

    private static async Task<SesionResponse> SesionAsync(Usuario usuario, SignInManager<Usuario> signIn)
    {
        var principal = await signIn.CreateUserPrincipalAsync(usuario);
        return new SesionResponse(
            usuario.Id, usuario.Nombre, usuario.Email ?? "",
            principal.FindFirstValue(ClaimsSitio.Rol) ?? "",
            principal.FindFirstValue(ClaimsSitio.EsAdministrador) == "true",
            usuario.SucursalId,
            [.. principal.FindAll(ClaimsSitio.Permiso).Select(c => c.Value)]);
    }
}
