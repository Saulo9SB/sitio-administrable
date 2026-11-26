using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sitio.Application.Common;
using Sitio.Application.Imagenes;
using Sitio.Domain.Content;
using Sitio.Domain.Tema;
using Sitio.Infrastructure.Almacenamiento;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

/// <summary>Logo guardado: clave completa del archivo (con extensión), alt y formato (<c>webp</c> o <c>svg</c>).</summary>
public sealed record LogoResponse(string Clave, string Alt, string Formato);

/// <summary>
/// API-069 (<c>PUT /tema/logo</c>, logo de identidad, alt de 3 a 150) y API-028 (<c>PUT /footer/logo</c>,
/// alt con los límites de <see cref="ImageLimits"/>). Multipart con <c>archivo</c> (PNG, WebP o SVG,
/// máximo 1 MB) y <c>alt</c>. El formato se decide por el contenido: PNG/WebP se recodifica a un solo
/// WebP sin EXIF; el SVG se revisa con <see cref="SanitizadorSvg"/> y se guarda re-serializado. Al
/// reemplazar, el archivo anterior se borra después de guardar la clave nueva (API-018).
/// </summary>
public static class LogosEndpoints
{
    public const long TamanoMaximo = 1024 * 1024;

    public const string PrefijoTema = "tema/logo";

    public const string PrefijoFooter = "footer/logo";

    public static RouteGroupBuilder MapLogos(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        admin.MapPut("/tema/logo", async Task<IResult> (IFormFile? archivo, [FromForm] string? alt, SitioDbContext db, ProcesadorImagenes procesador, CancellationToken ct) =>
        {
            var (logo, error) = await PrepararAsync(archivo, alt, TemaConfiguracion.LogoAltMinLength, TemaConfiguracion.LogoAltMaxLength, ct);
            if (logo is null)
            {
                return error!;
            }

            var tema = await db.TemaConfiguracion.SingleAsync(ct);
            return await GuardarAsync(logo, PrefijoTema, (clave, texto) => tema.CambiarLogo(clave, texto), db, procesador, ct);
        })
        // Igual que /imagenes/validar: el formulario multipart se protege con el CSRF del grupo (SEC-012).
        .DisableAntiforgery()
        .WithTags("tema");

        admin.MapPut("/footer/logo", async Task<IResult> (IFormFile? archivo, [FromForm] string? alt, SitioDbContext db, ProcesadorImagenes procesador, CancellationToken ct) =>
        {
            var (logo, error) = await PrepararAsync(archivo, alt, ImageLimits.AltMinLength, ImageLimits.AltMaxLength, ct);
            if (logo is null)
            {
                return error!;
            }

            var footer = await db.FooterSettings.SingleAsync(ct);
            return await GuardarAsync(logo, PrefijoFooter, (clave, texto) => footer.CambiarLogo(clave, texto), db, procesador, ct);
        })
        .DisableAntiforgery()
        .WithTags("contenido");

        return admin;
    }

    /// <summary>Logo ya validado: alt limpio y contenido listo (raster por recodificar o SVG ya sanitizado).</summary>
    private sealed record LogoListo(string Alt, byte[] Contenido, bool EsSvg);

    /// <summary>Valida alt y archivo y junta los errores por campo (<c>errors["alt"]</c>, <c>errors["archivo"]</c>).</summary>
    private static async Task<(LogoListo? Logo, IResult? Error)> PrepararAsync(
        IFormFile? archivo, string? alt, int altMin, int altMax, CancellationToken ct)
    {
        var errores = new Dictionary<string, string[]>();
        string? code = null;

        var altLimpio = Normalizar.Texto(alt);
        if (altLimpio is null)
        {
            errores["alt"] = ["El texto alternativo es obligatorio."];
        }
        else if (altLimpio.Length < altMin || altLimpio.Length > altMax)
        {
            errores["alt"] = [$"El texto alternativo debe tener de {altMin} a {altMax} caracteres."];
        }

        byte[]? contenido = null;
        var esSvg = false;
        if (archivo is null || archivo.Length == 0)
        {
            code = "archivo_requerido";
            errores["archivo"] = ["Adjunta el logo en el campo 'archivo'."];
        }
        else if (archivo.Length > TamanoMaximo)
        {
            // No se lee más allá del máximo: un archivo enorme se corta antes de cargarlo.
            code = ValidadorImagen.ArchivoMuyGrande;
            errores["archivo"] = ["El logo pesa más de 1 MB."];
        }
        else
        {
            using var memoria = new MemoryStream((int)archivo.Length);
            await archivo.CopyToAsync(memoria, ct);
            var bytes = memoria.ToArray();
            var (codigo, mensaje, listo, svg) = RevisarArchivo(bytes);
            if (codigo is not null)
            {
                code = codigo;
                errores["archivo"] = [mensaje!];
            }
            else
            {
                (contenido, esSvg) = (listo, svg);
            }
        }

        if (errores.Count > 0)
        {
            return (null, ErrorCampos(errores, code));
        }

        return (new LogoListo(altLimpio!, contenido!, esSvg), null);
    }

    /// <summary>Formato por contenido: PNG o WebP (ancho mínimo de logo) o SVG seguro. JPG u otro → <c>formato_invalido</c>.</summary>
    private static (string? Codigo, string? Mensaje, byte[]? Contenido, bool EsSvg) RevisarArchivo(byte[] bytes)
    {
        if (ValidadorImagen.Leer(bytes) is { } raster)
        {
            if (raster.Formato is not (FormatoImagen.Png or FormatoImagen.WebP))
            {
                return (ValidadorImagen.FormatoInvalido, "El logo debe ser PNG, WebP o SVG.", null, false);
            }

            var validacion = ValidadorImagen.Validar(bytes, UsoImagen.Logo);
            return validacion.Valida
                ? (null, null, bytes, false)
                : (validacion.Codigo, validacion.Mensaje, null, false);
        }

        if (!SanitizadorSvg.PareceSvg(bytes))
        {
            return (ValidadorImagen.FormatoInvalido, "El logo debe ser PNG, WebP o SVG.", null, false);
        }

        var svg = SanitizadorSvg.Sanitizar(bytes);
        return svg.Valido
            ? (null, null, svg.Contenido, true)
            : (svg.Codigo, svg.Mensaje, null, false);
    }

    /// <summary>Sube el archivo, guarda la clave en la BD y, ya guardada, borra el logo anterior.</summary>
    private static async Task<IResult> GuardarAsync(
        LogoListo logo, string prefijo, Func<string, string, string?> cambiar, SitioDbContext db, ProcesadorImagenes procesador, CancellationToken ct)
    {
        string clave;
        try
        {
            clave = logo.EsSvg
                ? await procesador.GuardarSvgAsync(logo.Contenido, prefijo, ct)
                : await procesador.ProcesarLogoAsync(logo.Contenido, prefijo, ct);
        }
        catch (InvalidOperationException)
        {
            return ErrorCampos(new Dictionary<string, string[]> { ["archivo"] = ["No se pudo leer la imagen."] }, "imagen_invalida");
        }

        var anterior = cambiar(clave, logo.Alt);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Sin la clave en la BD no debe quedar el archivo subido. El error lo arma ApiExceptionHandler.
            await procesador.BorrarArchivoAsync(clave, CancellationToken.None);
            throw;
        }

        await procesador.BorrarArchivoAsync(anterior, CancellationToken.None);
        return TypedResults.Ok(new LogoResponse(clave, logo.Alt, logo.EsSvg ? "svg" : "webp"));
    }

    /// <summary>400 con <c>errors</c> por campo y, si el problema es el archivo, su <c>code</c>.</summary>
    private static ValidationProblem ErrorCampos(Dictionary<string, string[]> errores, string? code) =>
        TypedResults.ValidationProblem(
            errores,
            title: "El logo no es válido.",
            extensions: code is null ? null : new Dictionary<string, object?> { ["code"] = code });
}
