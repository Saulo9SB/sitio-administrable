using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Catalogos;
using Sitio.Application.Common;
using Sitio.Application.Contenido;
using Sitio.Application.Imagenes;
using Sitio.Domain.Common;
using Sitio.Domain.Content;
using Sitio.Infrastructure.Almacenamiento;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

/// <summary>
/// Imágenes del contenido del sitio, con el pipeline de API-016/017/018 (validar por contenido,
/// recodificar a WebP en 3 anchos y borrar archivos que no lleguen a la BD).
/// <list type="bullet">
/// <item>API-020: <c>PUT /home/hero</c> (multipart: <c>archivo</c> + <c>alt</c>) sube o reemplaza la imagen principal del Home.</item>
/// <item>API-024: <c>POST /sections/{id}/images</c> agrega varias imágenes a una sección (máximo
/// <see cref="Section.MaxImagesPerSection"/>, todo o nada) y <c>PUT /section-images/{id}</c> edita alt y leyenda.</item>
/// <item>API-025: <c>PUT /section-images/{id}/file</c> reemplaza el archivo, <c>DELETE /section-images/{id}</c> elimina
/// (ocultando la sección si era su última imagen visible) y <c>PUT /sections/{id}/images/order</c> reordena.</item>
/// </list>
/// </summary>
public static partial class ImagenesContenidoEndpoints
{
    public const string PrefijoHome = "home";

    public const string PrefijoSecciones = "secciones";

    /// <summary>Campo multipart con los archivos de <c>POST /sections/{id}/images</c> (se repite una vez por archivo).</summary>
    public const string CampoArchivos = "archivos";

    public const string LimiteImagenes = "limite_imagenes";

    public static RouteGroupBuilder MapImagenesContenido(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        admin.MapPut("/home/hero", PutHeroAsync)
            // Igual que /products: el formulario multipart se protege con el CSRF del grupo (SEC-012).
            .DisableAntiforgery()
            .WithTags("contenido");

        admin.MapPost("/sections/{id:guid}/images", PostImagenesSeccionAsync)
            .DisableAntiforgery()
            .WithTags("contenido");

        admin.MapPut("/section-images/{id:guid}", async Task<IResult> (Guid id, EditarImagenSeccion cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.SectionImages.SingleOrDefaultAsync(i => i.Id == id, ct) is not { } imagen)
            {
                return ApiResults.NoEncontrado("La imagen no existe.");
            }

            imagen.Editar(Normalizar.Texto(cmd.Alt)!, Normalizar.Texto(cmd.Leyenda));
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(new SeccionImagenResponse(
                imagen.Id, imagen.ImageKey, imagen.AltText, imagen.Caption, imagen.SortOrder, imagen.Width, imagen.Height));
        }).WithValidation<EditarImagenSeccion>().WithTags("contenido");

        admin.MapPut("/section-images/{id:guid}/file", PutArchivoImagenSeccionAsync)
            .DisableAntiforgery()
            .WithTags("contenido");

        admin.MapDelete("/section-images/{id:guid}", DeleteImagenSeccionAsync).WithTags("contenido");

        // API-025: la lista debe traer todas las imágenes de la sección exactamente una vez (repetidos los rechaza el validador).
        admin.MapPut("/sections/{id:guid}/images/order", async Task<IResult> (Guid id, Reordenar cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Sections.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct) is not { } seccion)
            {
                return ApiResults.NoEncontrado("La sección no existe.");
            }

            var imagenes = await db.SectionImages.Where(i => i.SectionId == id).ToListAsync(ct);
            if (!imagenes.Select(i => i.Id).ToHashSet().SetEquals(cmd.Ids!) || imagenes.Count != cmd.Ids!.Count)
            {
                return SeccionesRedesEndpoints.OrdenInvalido("Envía todas las imágenes de esta sección, cada una una vez, sin ids de otras secciones.");
            }

            for (var i = 0; i < cmd.Ids.Count; i++)
            {
                imagenes.Single(im => im.Id == cmd.Ids[i]).CambiarOrden(i + 1);
            }

            // El UNIQUE (section_id, sort_order) es diferible: se revisa al confirmar este único SaveChanges.
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(await SeccionesRedesEndpoints.RespuestaAsync(db, seccion, [], ct));
        }).WithValidation<Reordenar>().WithTags("contenido");

        return admin;
    }

    /// <summary>
    /// API-025: reemplaza el archivo de una imagen de sección (multipart, campo <c>archivo</c>) y conserva
    /// alt, leyenda y orden. Mismo pipeline que API-024; las variantes anteriores se borran solo después de
    /// guardar la clave nueva y, si la BD falla, se borran las recién subidas (API-018).
    /// </summary>
    private static async Task<IResult> PutArchivoImagenSeccionAsync(
        Guid id, IFormFile? archivo, SitioDbContext db, ProcesadorImagenes procesador, CancellationToken ct)
    {
        if (await db.SectionImages.SingleOrDefaultAsync(i => i.Id == id, ct) is not { } imagen)
        {
            return ApiResults.NoEncontrado("La imagen no existe.");
        }

        if (archivo is null || archivo.Length == 0)
        {
            return Problema("archivo_requerido", "Adjunta la imagen en el campo 'archivo'.");
        }

        var (bytes, validacion) = await LeerAsync(archivo, UsoImagen.Seccion, ct);
        if (!validacion.Valida)
        {
            return Problema(validacion.Codigo!, validacion.Mensaje!);
        }

        string clave;
        try
        {
            clave = await procesador.ProcesarAsync(bytes, PrefijoSecciones, ct);
        }
        catch (InvalidOperationException)
        {
            return Problema("imagen_invalida", "No se pudo leer la imagen.");
        }

        var anterior = imagen.ImageKey;
        imagen.ReemplazarArchivo(clave, validacion.Ancho, validacion.Alto);
        try
        {
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            await procesador.BorrarAnteriorAsync(clave, CancellationToken.None);
            throw;
        }

        await procesador.BorrarAnteriorAsync(anterior, CancellationToken.None);
        return TypedResults.Ok(new SeccionImagenResponse(
            imagen.Id, imagen.ImageKey, imagen.AltText, imagen.Caption, imagen.SortOrder, imagen.Width, imagen.Height));
    }

    /// <summary>
    /// API-025: elimina la imagen, recompacta el orden de las restantes a 1..N y, ya confirmado, borra sus
    /// variantes. Si era la última de una sección visible, la sección se oculta en la misma transacción (RN-11)
    /// y la respuesta lo avisa (<see cref="ImagenSeccionEliminada"/>).
    /// </summary>
    private static async Task<IResult> DeleteImagenSeccionAsync(Guid id, SitioDbContext db, ProcesadorImagenes procesador, CancellationToken ct)
    {
        if (await db.SectionImages.SingleOrDefaultAsync(i => i.Id == id, ct) is not { } imagen)
        {
            return ApiResults.NoEncontrado("La imagen no existe.");
        }

        var seccion = await db.Sections.SingleAsync(s => s.Id == imagen.SectionId, ct);
        var restantes = await db.SectionImages.Where(i => i.SectionId == seccion.Id && i.Id != id).OrderBy(i => i.SortOrder).ToListAsync(ct);
        db.SectionImages.Remove(imagen);
        var orden = 1;
        foreach (var resto in restantes)
        {
            resto.CambiarOrden(orden++);
        }

        var oculta = restantes.Count == 0 && seccion.IsVisible;
        if (oculta)
        {
            seccion.Editar(seccion.Title, seccion.Description, seccion.Layout, isVisible: false);
        }

        await db.SaveChangesAsync(ct);
        await procesador.BorrarAnteriorAsync(imagen.ImageKey, CancellationToken.None);

        var respuesta = await SeccionesRedesEndpoints.RespuestaAsync(
            db, seccion, oculta ? [AvisosContenido.SeccionOcultaSinImagenes] : [], CancellationToken.None);
        return TypedResults.Ok(new ImagenSeccionEliminada(
            oculta,
            oculta ? "Era la última imagen de la sección: la sección se ocultó porque una sección visible necesita al menos una imagen." : null,
            respuesta));
    }

    /// <summary>
    /// API-020: el hero se valida con <see cref="UsoImagen.Hero"/> (mínimo 1600 px de ancho). La clave
    /// anterior se borra solo después de guardar la nueva; si la BD falla, se borran las variantes recién subidas.
    /// </summary>
    private static async Task<IResult> PutHeroAsync(
        IFormFile? archivo, [FromForm] string? alt, SitioDbContext db, ProcesadorImagenes procesador, CancellationToken ct)
    {
        var altLimpio = Normalizar.Texto(alt);
        if (TextosImagen.ErrorAlt(altLimpio) is { } errorAlt)
        {
            return ErroresCampo(new() { ["alt"] = [errorAlt] });
        }

        if (archivo is null || archivo.Length == 0)
        {
            return Problema("archivo_requerido", "Adjunta la imagen en el campo 'archivo'.");
        }

        var (bytes, validacion) = await LeerAsync(archivo, UsoImagen.Hero, ct);
        if (!validacion.Valida)
        {
            return Problema(validacion.Codigo!, validacion.Mensaje!);
        }

        string clave;
        try
        {
            clave = await procesador.ProcesarAsync(bytes, PrefijoHome, ct);
        }
        catch (InvalidOperationException)
        {
            return Problema("imagen_invalida", "No se pudo leer la imagen.");
        }

        var home = await db.SiteSettings.SingleAsync(CancellationToken.None);
        var anterior = home.HeroImageKey;
        home.CambiarHero(clave, altLimpio!);
        try
        {
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            // API-018: la BD sigue apuntando al hero anterior; el nuevo no debe quedar huérfano.
            await procesador.BorrarAnteriorAsync(clave, CancellationToken.None);
            throw;
        }

        await procesador.BorrarAnteriorAsync(anterior, CancellationToken.None);
        return TypedResults.Ok(ContenidoEndpoints.Respuesta(home));
    }

    /// <summary>
    /// API-024: el i-ésimo archivo del campo <c>archivos</c> (en el orden en que llegan) se empareja con
    /// <c>alt[i]</c> (obligatorio) y <c>leyenda[i]</c> (opcional), con i desde 0. Las imágenes se agregan al
    /// final de la sección en ese orden. Todo o nada: si el lote haría pasar la sección de
    /// <see cref="Section.MaxImagesPerSection"/> → 409 <c>limite_imagenes</c> sin subir nada; si una imagen
    /// no es válida → 400 sin subir nada; si falla la BD → se borran todas las variantes del lote.
    /// </summary>
    private static async Task<IResult> PostImagenesSeccionAsync(
        Guid id, IFormCollection form, SitioDbContext db, ProcesadorImagenes procesador, CancellationToken ct)
    {
        if (!await db.Sections.AnyAsync(s => s.Id == id, ct))
        {
            return ApiResults.NoEncontrado("La sección no existe.");
        }

        var archivos = form.Files.GetFiles(CampoArchivos);
        if (archivos.Count == 0)
        {
            return Problema("archivo_requerido", $"Adjunta al menos una imagen en el campo '{CampoArchivos}'.");
        }

        var errores = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var clave in form.Keys)
        {
            if (CampoIndexado().Match(clave) is { Success: true } m
                && (!int.TryParse(m.Groups["i"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var i) || i >= archivos.Count))
            {
                errores[clave] = ["No hay un archivo con ese índice."];
            }
        }

        var textos = new List<(string Alt, string? Leyenda)>(archivos.Count);
        for (var i = 0; i < archivos.Count; i++)
        {
            var alt = Normalizar.Texto(form[$"alt[{i}]"].ToString());
            var leyenda = Normalizar.Texto(form[$"leyenda[{i}]"].ToString());
            if (TextosImagen.ErrorAlt(alt) is { } errorAlt)
            {
                errores[$"alt[{i}]"] = [errorAlt];
            }

            if (TextosImagen.ErrorLeyenda(leyenda) is { } errorLeyenda)
            {
                errores[$"leyenda[{i}]"] = [errorLeyenda];
            }

            textos.Add((alt!, leyenda));
        }

        if (errores.Count > 0)
        {
            return ErroresCampo(errores);
        }

        var existentes = await db.SectionImages.CountAsync(i => i.SectionId == id, ct);
        if (existentes + archivos.Count > Section.MaxImagesPerSection)
        {
            throw new BusinessRuleException(LimiteImagenes,
                $"Una sección admite como máximo {Section.MaxImagesPerSection} imágenes; ya tiene {existentes} y se intentaron agregar {archivos.Count}.");
        }

        // Se validan todas antes de subir la primera: una inválida no deja archivos a medias.
        var leidas = new List<(byte[] Bytes, ImagenValidada Validacion)>(archivos.Count);
        for (var i = 0; i < archivos.Count; i++)
        {
            if (archivos[i].Length == 0)
            {
                return Problema("archivo_requerido", $"El archivo {i} está vacío.", i);
            }

            var leida = await LeerAsync(archivos[i], UsoImagen.Seccion, ct);
            if (!leida.Validacion.Valida)
            {
                return Problema(leida.Validacion.Codigo!, leida.Validacion.Mensaje!, i);
            }

            leidas.Add(leida);
        }

        var claves = new List<string>(leidas.Count);
        try
        {
            foreach (var (bytes, _) in leidas)
            {
                claves.Add(await procesador.ProcesarAsync(bytes, PrefijoSecciones, ct));
            }
        }
        catch (InvalidOperationException)
        {
            await BorrarAsync(procesador, claves);
            return Problema("imagen_invalida", "No se pudo leer una de las imágenes.", claves.Count);
        }
        catch
        {
            await BorrarAsync(procesador, claves);
            throw;
        }

        try
        {
            var orden = await db.SectionImages.Where(i => i.SectionId == id).MaxAsync(i => (int?)i.SortOrder, CancellationToken.None) ?? 0;
            for (var i = 0; i < claves.Count; i++)
            {
                var imagen = new SectionImage(id, claves[i], textos[i].Alt, ++orden, leidas[i].Validacion.Ancho, leidas[i].Validacion.Alto);
                imagen.Editar(textos[i].Alt, textos[i].Leyenda);
                db.SectionImages.Add(imagen);
            }

            // Un solo SaveChanges = una transacción: el trigger del máximo (ck_section_image_maximo) revierte el lote completo.
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            await BorrarAsync(procesador, claves);
            throw;
        }

        var seccion = await db.Sections.AsNoTracking().SingleAsync(s => s.Id == id, CancellationToken.None);
        return TypedResults.Created($"{AdminEndpoints.Prefix}/sections/{id}",
            await SeccionesRedesEndpoints.RespuestaAsync(db, seccion, [], CancellationToken.None));
    }

    private static async Task<(byte[] Bytes, ImagenValidada Validacion)> LeerAsync(IFormFile archivo, UsoImagen uso, CancellationToken ct)
    {
        // No se lee más allá del máximo permitido: un archivo enorme se rechaza antes de cargarlo.
        if (archivo.Length > ValidadorImagen.TamanoMaximo)
        {
            return ([], ImagenValidada.Error(ValidadorImagen.ArchivoMuyGrande, "La imagen pesa más de 5 MB."));
        }

        using var memoria = new MemoryStream((int)archivo.Length);
        await archivo.CopyToAsync(memoria, ct);
        var bytes = memoria.ToArray();
        return (bytes, ValidadorImagen.Validar(bytes, uso));
    }

    private static async Task BorrarAsync(ProcesadorImagenes procesador, IEnumerable<string> claves)
    {
        foreach (var clave in claves)
        {
            await procesador.BorrarAnteriorAsync(clave, CancellationToken.None);
        }
    }

    [GeneratedRegex(@"^(alt|leyenda)\[(?<i>[^\]]*)\]$", RegexOptions.CultureInvariant)]
    private static partial Regex CampoIndexado();

    private static ValidationProblem ErroresCampo(Dictionary<string, string[]> errores) =>
        TypedResults.ValidationProblem(errores, title: "Hay datos por corregir.");

    /// <summary>400 de imagen con <c>code</c>; en un lote, <c>indice</c> dice qué archivo (desde 0) lo causó.</summary>
    private static ProblemHttpResult Problema(string code, string detail, int? indice = null)
    {
        var extensiones = new Dictionary<string, object?> { ["code"] = code };
        if (indice is { } i)
        {
            extensiones["indice"] = i;
        }

        return TypedResults.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "La imagen no es válida.",
            detail: detail,
            extensions: extensiones);
    }
}
