using FluentValidation;
using Sitio.Domain.Common;

namespace Sitio.Application.Common;

/// <summary>
/// Normalización de entrada, la misma que aplica el endpoint antes de guardar: así el validador
/// revisa exactamente lo que se va a guardar.
/// </summary>
public static class Normalizar
{
    /// <summary>Recorta; vacío → null.</summary>
    public static string? Texto(string? valor) => Domain.Common.Texto.Limpio(valor);

    /// <summary>Solo los dígitos ("+52 (477) 123-4567" → "524771234567"); sin dígitos → null.</summary>
    public static string? Digitos(string? valor)
    {
        if (valor is null)
        {
            return null;
        }

        var digitos = new string([.. valor.Where(char.IsAsciiDigit)]);
        return digitos.Length == 0 ? null : digitos;
    }

    /// <summary>Recorta y pasa a mayúsculas (claves como PZA o H87); vacío → null.</summary>
    public static string? Mayusculas(string? valor) => Texto(valor)?.ToUpperInvariant();

    /// <summary>Color <c>#rrggbb</c> en minúsculas, como lo guarda la BD.</summary>
    public static string? Color(string? valor) => Texto(valor)?.ToLowerInvariant();
}

/// <summary>Reglas comunes con mensajes en español.</summary>
public static class ReglasComunes
{
    public const string SlugPattern = "^[a-z0-9]+(-[a-z0-9]+)*$";

    public static IRuleBuilderOptions<T, string?> TextoObligatorio<T>(this IRuleBuilder<T, string?> regla, int min, int max) =>
        regla
            .NotEmpty().WithMessage("Es obligatorio.")
            .Length(min, max).WithMessage(min > 1 ? $"Debe tener entre {min} y {max} caracteres." : $"Máximo {max} caracteres.");

    public static IRuleBuilderOptions<T, string?> TextoOpcional<T>(this IRuleBuilder<T, string?> regla, int max) =>
        regla.MaximumLength(max).WithMessage($"Máximo {max} caracteres.");

    public static IRuleBuilderOptions<T, string?> UrlHttps<T>(this IRuleBuilder<T, string?> regla, int max) =>
        regla
            .MaximumLength(max).WithMessage($"Máximo {max} caracteres.")
            .Must(url => url is null || (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps))
            .WithMessage("Debe ser una dirección que empiece con https://.");

    public static IRuleBuilderOptions<T, string?> Slug<T>(this IRuleBuilder<T, string?> regla, int max) =>
        regla
            .MaximumLength(max).WithMessage($"Máximo {max} caracteres.")
            .Matches(SlugPattern).WithMessage("Solo minúsculas, números y guiones simples (ej. rosas-del-bajio).");

    public static IRuleBuilderOptions<T, string?> ColorHex<T>(this IRuleBuilder<T, string?> regla) =>
        regla
            .NotEmpty().WithMessage("Es obligatorio.")
            .Matches("^#[0-9a-f]{6}$").WithMessage("Debe ser un color #rrggbb (ej. #1d4f80).");
}
