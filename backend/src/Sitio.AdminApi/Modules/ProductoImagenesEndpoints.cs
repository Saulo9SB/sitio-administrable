using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Common;
using Sitio.Application.Imagenes;
using Sitio.Domain.Common;
using Sitio.Domain.Content;
using Sitio.Domain.Productos;
using Sitio.Infrastructure.Almacenamiento;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

/// <summary>
/// Galería de imágenes del producto (<c>/api/admin/products/{id}/images</c>, permisos productos.ver / productos.editar).
/// API-036: hasta 5 imágenes, una principal, alt obligatorio 5-150.
/// </summary>
public static class ProductoImagenesEndpoints
{
    public static RouteGroupBuilder MapProductoImagenes(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        var grupo = admin.MapGroup("/products/{id:guid}/images")
            .WithTags("productos");

        // 1. GET "/" → imágenes del producto ordenadas por Orden
        grupo.MapGet("/", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
        {
            var existe = await db.Productos.AnyAsync(p => p.Id == id, ct);
            if (!existe)
            {
                return ApiResults.NoEncontrado("El producto no existe.");
            }

            var imagenes = await db.ProductoImagenes
                .Where(i => i.ProductoId == id)
                .OrderBy(i => i.Orden)
                .Select(i => new
                {
                    i.Id,
                    i.ImagenClave,
                    i.TextoAlternativo,
                    i.Orden,
                    i.EsPrincipal,
                    i.Ancho,
                    i.Alto,
                })
                .ToListAsync(ct);

            return TypedResults.Ok(imagenes);
        });

        // 2. POST "/" multipart → agrega imagen
        grupo.MapPost("/", async Task<IResult> (
            Guid id,
            IFormFile? archivo,
            [FromForm] string? alt,
            SitioDbContext db,
            ProcesadorImagenes procesador,
            CancellationToken ct) =>
        {
            var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (producto is null)
            {
                return ApiResults.NoEncontrado("El producto no existe.");
            }

            var conteo = await db.ProductoImagenes.CountAsync(i => i.ProductoId == id, ct);
            if (conteo >= ProductoImagen.MaxPorProducto)
            {
                throw new BusinessRuleException("limite_imagenes", "Un producto puede tener como máximo 5 imágenes.");
            }

            var limpio = Normalizar.Texto(alt);
            if (limpio is null || limpio.Length < ImageLimits.AltMinLength || limpio.Length > ImageLimits.AltMaxLength)
            {
                return ErrorCampo("alt", $"El texto alternativo es obligatorio, de {ImageLimits.AltMinLength} a {ImageLimits.AltMaxLength} caracteres.");
            }

            if (archivo is null || archivo.Length == 0)
            {
                return Problema("archivo_requerido", "Adjunta la imagen en el campo 'archivo'.");
            }

            if (archivo.Length > ValidadorImagen.TamanoMaximo)
            {
                return Problema(ValidadorImagen.ArchivoMuyGrande, "La imagen pesa más de 5 MB.");
            }

            using var memoria = new MemoryStream((int)archivo.Length);
            await archivo.CopyToAsync(memoria, ct);
            var bytes = memoria.ToArray();
            var validacion = ValidadorImagen.Validar(bytes, UsoImagen.Producto);
            if (!validacion.Valida)
            {
                return Problema(validacion.Codigo!, validacion.Mensaje!);
            }

            string clave;
            try
            {
                clave = await procesador.ProcesarAsync(bytes, ProductosEndpoints.PrefijoImagenes, ct);
            }
            catch (InvalidOperationException)
            {
                return Problema("imagen_invalida", "No se pudo leer la imagen.");
            }

            var esPrincipal = conteo == 0;
            var orden = conteo + 1;

            var imagen = new ProductoImagen(id, clave, limpio, orden, esPrincipal, validacion.Ancho, validacion.Alto);
            db.ProductoImagenes.Add(imagen);

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex)
            {
                await procesador.BorrarAnteriorAsync(clave, CancellationToken.None);
                var problema = DbConstraintErrors.From(ex);
                if (problema is not null)
                {
                    return TypedResults.Problem(problema);
                }
                throw;
            }

            return TypedResults.Created($"/api/admin/products/{id}/images/{imagen.Id}", new
            {
                imagen.Id,
                imagen.ImagenClave,
                imagen.TextoAlternativo,
                imagen.Orden,
                imagen.EsPrincipal,
                imagen.Ancho,
                imagen.Alto,
            });
        })
        .DisableAntiforgery();

        // 3. PUT "/{imagenId:guid}" JSON { alt, esPrincipal }
        grupo.MapPut("/{imagenId:guid}", async Task<IResult> (
            Guid id,
            Guid imagenId,
            EditarImagenProducto body,
            SitioDbContext db,
            CancellationToken ct) =>
        {
            var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (producto is null)
            {
                return ApiResults.NoEncontrado("El producto no existe.");
            }

            var imagen = await db.ProductoImagenes.FirstOrDefaultAsync(i => i.Id == imagenId && i.ProductoId == id, ct);
            if (imagen is null)
            {
                return ApiResults.NoEncontrado("La imagen no existe.");
            }

            if (body.Alt is not null)
            {
                var limpio = Normalizar.Texto(body.Alt);
                if (limpio is null || limpio.Length < ImageLimits.AltMinLength || limpio.Length > ImageLimits.AltMaxLength)
                {
                    return ErrorCampo("alt", $"El texto alternativo es obligatorio, de {ImageLimits.AltMinLength} a {ImageLimits.AltMaxLength} caracteres.");
                }
                imagen.CambiarTextoAlternativo(limpio);
            }

            if (!body.EsPrincipal && imagen.EsPrincipal)
            {
                throw new BusinessRuleException("principal_requerida", "Elige otra imagen como principal; siempre debe haber una.");
            }

            if (body.EsPrincipal && !imagen.EsPrincipal)
            {
                // Dos pasos en una transacción: el índice único ux_producto_imagen_principal no admite
                // dos principales ni a mitad del UPDATE, y si el segundo paso falla el producto no
                // puede quedar sin principal. Las violaciones las traduce ApiExceptionHandler (409).
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                var principalActual = await db.ProductoImagenes.FirstOrDefaultAsync(i => i.ProductoId == id && i.EsPrincipal, ct);
                principalActual?.MarcarPrincipal(false);
                await db.SaveChangesAsync(ct);
                imagen.MarcarPrincipal(true);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            else
            {
                await db.SaveChangesAsync(ct);
            }

            return TypedResults.Ok(new
            {
                imagen.Id,
                imagen.ImagenClave,
                imagen.TextoAlternativo,
                imagen.Orden,
                imagen.EsPrincipal,
                imagen.Ancho,
                imagen.Alto,
            });
        });

        // 4. PUT "/{imagenId:guid}/archivo" multipart → reemplaza archivo
        grupo.MapPut("/{imagenId:guid}/archivo", async Task<IResult> (
            Guid id,
            Guid imagenId,
            IFormFile? archivo,
            SitioDbContext db,
            ProcesadorImagenes procesador,
            CancellationToken ct) =>
        {
            var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (producto is null)
            {
                return ApiResults.NoEncontrado("El producto no existe.");
            }

            var imagen = await db.ProductoImagenes.FirstOrDefaultAsync(i => i.Id == imagenId && i.ProductoId == id, ct);
            if (imagen is null)
            {
                return ApiResults.NoEncontrado("La imagen no existe.");
            }

            if (archivo is null || archivo.Length == 0)
            {
                return Problema("archivo_requerido", "Adjunta la imagen en el campo 'archivo'.");
            }

            if (archivo.Length > ValidadorImagen.TamanoMaximo)
            {
                return Problema(ValidadorImagen.ArchivoMuyGrande, "La imagen pesa más de 5 MB.");
            }

            using var memoria = new MemoryStream((int)archivo.Length);
            await archivo.CopyToAsync(memoria, ct);
            var bytes = memoria.ToArray();
            var validacion = ValidadorImagen.Validar(bytes, UsoImagen.Producto);
            if (!validacion.Valida)
            {
                return Problema(validacion.Codigo!, validacion.Mensaje!);
            }

            string claveNueva;
            try
            {
                claveNueva = await procesador.ProcesarAsync(bytes, ProductosEndpoints.PrefijoImagenes, ct);
            }
            catch (InvalidOperationException)
            {
                return Problema("imagen_invalida", "No se pudo leer la imagen.");
            }

            var claveAnterior = imagen.ImagenClave;
            imagen.ReemplazarArchivo(claveNueva, validacion.Ancho, validacion.Alto);

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex)
            {
                await procesador.BorrarAnteriorAsync(claveNueva, CancellationToken.None);
                var problema = DbConstraintErrors.From(ex);
                if (problema is not null)
                {
                    return TypedResults.Problem(problema);
                }
                throw;
            }

            await procesador.BorrarAnteriorAsync(claveAnterior, CancellationToken.None);

            return TypedResults.Ok(new
            {
                imagen.Id,
                imagen.ImagenClave,
                imagen.TextoAlternativo,
                imagen.Orden,
                imagen.EsPrincipal,
                imagen.Ancho,
                imagen.Alto,
            });
        })
        .DisableAntiforgery();

        // 5. PUT "/orden" JSON { ids: Guid[] }
        grupo.MapPut("/orden", async Task<IResult> (
            Guid id,
            OrdenImagenes body,
            SitioDbContext db,
            CancellationToken ct) =>
        {
            var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (producto is null)
            {
                return ApiResults.NoEncontrado("El producto no existe.");
            }

            var ids = body.Ids;
            if (ids is null || ids.Count == 0)
            {
                throw new BusinessRuleException("orden_incompleto", "Debe enviar todas las imágenes del producto exactamente una vez.");
            }

            var imagenes = await db.ProductoImagenes
                .Where(i => i.ProductoId == id)
                .ToListAsync(ct);

            if (imagenes.Count != ids.Count)
            {
                throw new BusinessRuleException("orden_incompleto", "Debe enviar todas las imágenes del producto exactamente una vez.");
            }

            var idsSet = new HashSet<Guid>(ids);
            if (idsSet.Count != ids.Count || imagenes.Any(i => !idsSet.Contains(i.Id)))
            {
                throw new BusinessRuleException("orden_incompleto", "Debe enviar todas las imágenes del producto exactamente una vez.");
            }

            for (int i = 0; i < ids.Count; i++)
            {
                var img = imagenes.First(im => im.Id == ids[i]);
                img.CambiarOrden(i + 1);
            }

            await db.SaveChangesAsync(ct);

            var resultado = await db.ProductoImagenes
                .Where(i => i.ProductoId == id)
                .OrderBy(i => i.Orden)
                .Select(i => new
                {
                    i.Id,
                    i.ImagenClave,
                    i.TextoAlternativo,
                    i.Orden,
                    i.EsPrincipal,
                    i.Ancho,
                    i.Alto,
                })
                .ToListAsync(ct);

            return TypedResults.Ok(resultado);
        });

        // 6. DELETE "/{imagenId:guid}"
        grupo.MapDelete("/{imagenId:guid}", async Task<IResult> (
            Guid id,
            Guid imagenId,
            SitioDbContext db,
            ProcesadorImagenes procesador,
            CancellationToken ct) =>
        {
            var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (producto is null)
            {
                return ApiResults.NoEncontrado("El producto no existe.");
            }

            var imagen = await db.ProductoImagenes.FirstOrDefaultAsync(i => i.Id == imagenId && i.ProductoId == id, ct);
            if (imagen is null)
            {
                return ApiResults.NoEncontrado("La imagen no existe.");
            }

            if (imagen.EsPrincipal)
            {
                throw new BusinessRuleException("principal_requerida", "No puedes eliminar la imagen principal: elige otra como principal primero.");
            }

            var clave = imagen.ImagenClave;
            var ordenEliminado = imagen.Orden;

            db.ProductoImagenes.Remove(imagen);

            // Renumerar el orden de las restantes
            var restantes = await db.ProductoImagenes
                .Where(i => i.ProductoId == id && i.Orden > ordenEliminado)
                .OrderBy(i => i.Orden)
                .ToListAsync(ct);

            foreach (var img in restantes)
            {
                img.CambiarOrden(img.Orden - 1);
            }

            await db.SaveChangesAsync(ct);

            await procesador.BorrarAnteriorAsync(clave, CancellationToken.None);

            return TypedResults.NoContent();
        });

        return admin;
    }

    private static ValidationProblem ErrorCampo(string campo, string mensaje) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensaje] });

    private static ProblemHttpResult Problema(string code, string detail) => TypedResults.Problem(
        statusCode: StatusCodes.Status400BadRequest,
        title: "La imagen no es válida.",
        detail: detail,
        extensions: new Dictionary<string, object?> { ["code"] = code });

    /// <summary>API-036: cuerpo para editar alt y principal de una imagen.</summary>
    public sealed record EditarImagenProducto(string? Alt, bool EsPrincipal);

    /// <summary>API-036: cuerpo para reordenar la galería.</summary>
    public sealed record OrdenImagenes(IReadOnlyList<Guid>? Ids);
}