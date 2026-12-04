using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sitio.Application.Common;
using Sitio.Application.Imagenes;
using Sitio.Domain.Common;
using Sitio.Domain.Content;
using Sitio.Domain.Productos;
using Sitio.Infrastructure.Almacenamiento;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

/// <summary>
/// Productos del catálogo (<c>/api/admin/products</c>, permisos productos.ver / productos.editar).
/// API-032: alta rápida en borrador con nombre e imagen principal (RN-PR01); el SKU lo asigna la BD.
/// La lista (API-037) está en <see cref="ProductosLista"/>; detalle, edición y estados (API-033 a API-035)
/// en <see cref="ProductosEdicion"/>.
/// </summary>
public static class ProductosEndpoints
{
    public const string Ruta = "/products";

    public const string PrefijoImagenes = "productos";

    public static RouteGroupBuilder MapProductos(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        admin.MapPost(Ruta, async Task<IResult> (IFormFile? archivo, [FromForm] string? nombre, SitioDbContext db, ProcesadorImagenes procesador, CancellationToken ct) =>
        {
            var limpio = Normalizar.Texto(nombre);
            if (limpio is null)
            {
                return ErrorCampo("nombre", "El nombre es obligatorio.");
            }

            if (limpio.Length > Producto.NombreMaxLength)
            {
                return ErrorCampo("nombre", $"El nombre admite hasta {Producto.NombreMaxLength} caracteres.");
            }

            var slugBase = Texto.Slug(limpio);
            if (slugBase.Length == 0)
            {
                return ErrorCampo("nombre", "El nombre necesita al menos una letra o un número.");
            }

            if (archivo is null || archivo.Length == 0)
            {
                return Problema("archivo_requerido", "Adjunta la imagen principal en el campo 'archivo'.");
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

            var slug = await SlugLibreAsync(db, slugBase, ct);

            string clave;
            try
            {
                clave = await procesador.ProcesarAsync(bytes, PrefijoImagenes, ct);
            }
            catch (InvalidOperationException)
            {
                return Problema("imagen_invalida", "No se pudo leer la imagen.");
            }

            var producto = new Producto(limpio, slug);
            db.Productos.Add(producto);
            // El alt inicial es el nombre (mínimo 5 caracteres en la BD); se edita en la galería (API-036).
            db.ProductoImagenes.Add(new ProductoImagen(producto.Id, clave, AltInicial(limpio), 1, true, validacion.Ancho, validacion.Alto));
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // API-018: sin producto no debe quedar la imagen subida. El 409 lo arma ApiExceptionHandler.
                await procesador.BorrarAnteriorAsync(clave, CancellationToken.None);
                throw;
            }

            return TypedResults.Created($"/api/admin/products/{producto.Id}", new
            {
                id = producto.Id,
                sku = producto.Sku,
                nombre = producto.Nombre,
                slug = producto.Slug,
                estado = producto.Estado.ToString().ToLowerInvariant(),
                imagenPrincipal = clave,
            });
        })
        // Igual que /imagenes/validar: el formulario multipart se protege con el CSRF del grupo (SEC-012).
        .DisableAntiforgery()
        .WithTags("productos");

        admin.MapProductosLista();
        admin.MapProductosEdicion();
        admin.MapProductosImportacion();
        admin.MapProductosImagenesZip();
        return admin;
    }

    /// <summary>
    /// API-032 / API-040: texto alternativo inicial de una imagen de producto: el nombre, o "Foto de …"
    /// si es más corto que el mínimo de <see cref="ImageLimits.AltMinLength"/>.
    /// </summary>
    internal static string AltInicial(string nombre) =>
        nombre.Length >= ImageLimits.AltMinLength ? nombre : $"Foto de {nombre}";

    /// <summary>El slug del nombre o, si ya lo usa otro producto, con un sufijo corto (<c>rosa-roja-3f9a</c>).</summary>
    internal static async Task<string> SlugLibreAsync(SitioDbContext db, string slugBase, CancellationToken ct)
    {
        var slug = slugBase;
        while (await db.Productos.AnyAsync(p => p.Slug == slug, ct))
        {
            var sufijo = Guid.NewGuid().ToString("N")[..4];
            slug = $"{slugBase[..Math.Min(slugBase.Length, Producto.SlugMaxLength - 5)].TrimEnd('-')}-{sufijo}";
        }

        return slug;
    }

    private static ValidationProblem ErrorCampo(string campo, string mensaje) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensaje] });

    private static ProblemHttpResult Problema(string code, string detail) => TypedResults.Problem(
        statusCode: StatusCodes.Status400BadRequest,
        title: "La imagen no es válida.",
        detail: detail,
        extensions: new Dictionary<string, object?> { ["code"] = code });
}
