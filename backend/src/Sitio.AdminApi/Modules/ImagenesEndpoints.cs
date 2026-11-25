using Microsoft.AspNetCore.Mvc;
using Sitio.Application.Imagenes;

namespace Sitio.AdminApi.Modules;

/// <summary>
/// API-016: valida una imagen por contenido (firma, peso y ancho mínimo según el uso) sin
/// guardarla. Los endpoints de subida (API-017/018) usan el mismo <see cref="ValidadorImagen"/>.
/// </summary>
public static class ImagenesEndpoints
{
    public static RouteGroupBuilder MapImagenes(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        admin.MapPost("/imagenes/validar", async Task<IResult> (IFormFile? archivo, [FromForm] string? uso, CancellationToken ct) =>
        {
            if (archivo is null || archivo.Length == 0)
            {
                return Problema("archivo_requerido", "Adjunta una imagen en el campo 'archivo'.");
            }

            if (!Enum.TryParse<UsoImagen>(uso, ignoreCase: true, out var usoImagen) || int.TryParse(uso, out _))
            {
                return Problema("uso_invalido", "Indica el uso: hero, seccion, producto o logo.");
            }

            // No se lee más allá del máximo permitido: un archivo enorme se corta antes de cargarlo.
            if (archivo.Length > ValidadorImagen.TamanoMaximo)
            {
                return Problema(ValidadorImagen.ArchivoMuyGrande, "La imagen pesa más de 5 MB.");
            }

            using var memoria = new MemoryStream((int)archivo.Length);
            await archivo.CopyToAsync(memoria, ct);
            var resultado = ValidadorImagen.Validar(memoria.GetBuffer().AsSpan(0, (int)memoria.Length), usoImagen);
            return resultado.Valida
                ? TypedResults.Ok(new { formato = resultado.Formato!.Value.ToString().ToLowerInvariant(), ancho = resultado.Ancho, alto = resultado.Alto })
                : Problema(resultado.Codigo!, resultado.Mensaje!);
        })
        // ⚠️ Sin antiforgery mientras no haya sesión: SEC-012 agrega la protección CSRF al grupo.
        .DisableAntiforgery()
        .WithTags("imagenes");

        return admin;
    }

    private static Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult Problema(string code, string detail) => TypedResults.Problem(
        statusCode: StatusCodes.Status400BadRequest,
        title: "La imagen no es válida.",
        detail: detail,
        extensions: new Dictionary<string, object?> { ["code"] = code });
}
