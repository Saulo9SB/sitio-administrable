using Microsoft.AspNetCore.Identity;
using Sitio.Infrastructure.Identity;

namespace Sitio.AdminApi.Security;

/// <summary>SEC-003: además de las reglas de Identity (10+ caracteres con un número), exige una letra.</summary>
public sealed class ValidadorContrasenaConLetra : IPasswordValidator<Usuario>
{
    public Task<IdentityResult> ValidateAsync(UserManager<Usuario> manager, Usuario user, string? password) =>
        Task.FromResult(password is not null && password.Any(char.IsLetter)
            ? IdentityResult.Success
            : IdentityResult.Failed(new IdentityError { Code = "PasswordRequiresLetter", Description = "La contraseña debe tener al menos una letra." }));
}

/// <summary>Mensajes de Identity en español (los que ve el usuario al cambiar su contraseña).</summary>
public sealed class ErroresIdentityEnEspanol : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"La contraseña debe tener al menos {length} caracteres." };

    public override IdentityError PasswordRequiresDigit() =>
        new() { Code = nameof(PasswordRequiresDigit), Description = "La contraseña debe tener al menos un número." };

    public override IdentityError PasswordMismatch() =>
        new() { Code = nameof(PasswordMismatch), Description = "La contraseña actual no es correcta." };

    public override IdentityError DuplicateEmail(string email) =>
        new() { Code = nameof(DuplicateEmail), Description = "Ya existe un usuario con ese correo." };

    public override IdentityError DuplicateUserName(string userName) =>
        new() { Code = nameof(DuplicateUserName), Description = "Ya existe un usuario con ese correo." };

    public override IdentityError InvalidEmail(string? email) =>
        new() { Code = nameof(InvalidEmail), Description = "El correo no es válido." };
}

/// <summary>
/// SEC-003: un usuario con contraseña temporal solo puede cambiarla, consultar su sesión y cerrar
/// sesión; cualquier otra petición responde 403 con <c>password_change_required</c>.
/// </summary>
public static class ContrasenaTemporal
{
    public const string Claim = "debe_cambiar_contrasena";
    public const string Codigo = "password_change_required";

    private static readonly string[] Permitidas =
    [
        "/api/admin/auth/change-password", "/api/admin/auth/logout", "/api/admin/auth/me", "/api/admin/auth/csrf",
    ];

    public static IApplicationBuilder UseContrasenaTemporal(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var path = context.Request.Path.Value ?? "";
        if (context.User.HasClaim(Claim, "true")
            && path.StartsWith(Errors.AdminEndpoints.Prefix + "/", StringComparison.Ordinal)
            && !Permitidas.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            await Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Cambia tu contraseña.",
                detail: "Tu contraseña es temporal: cámbiala para continuar.",
                extensions: new Dictionary<string, object?> { ["code"] = Codigo }).ExecuteAsync(context).ConfigureAwait(false);
            return;
        }

        await next(context).ConfigureAwait(false);
    });
}
