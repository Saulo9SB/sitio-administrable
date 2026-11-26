using System.IO.Compression;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sitio.Application.Catalogos;
using Sitio.Application.Imagenes;
using Sitio.Domain.Productos;
using Sitio.Infrastructure.Almacenamiento;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

/// <summary>
/// API-040: <c>POST /api/admin/products/images/import</c> (multipart, campo <c>archivo</c> con un ZIP).
/// Cada imagen se asigna al producto cuyo SKU o código de barras es el nombre del archivo sin extensión:
/// como principal si no tenía, o a la galería si hay lugar (máx. 5). Responde un reporte con asignadas,
/// agregadas, no encontrados y rechazadas.
/// Seguridad (zip slip / zip bomb): antes de tocar nada se revisa todo el ZIP y se rechaza completo (400)
/// si alguna ruta es absoluta, sube de carpeta (<c>..</c>) o usa separadores raros; si pasa de 50 MB,
/// de 200 entradas, de 5 MB por imagen descomprimida o de 200 MB descomprimidos en total. Las entradas
/// se leen solo en memoria y con límite; nunca se escriben en disco.
/// </summary>
public static class ProductosImagenesZip
{
    public const long TamanoMaximoZip = 50L * 1024 * 1024;

    public const int MaximoEntradas = 200;

    public const long TamanoMaximoDescomprimido = 200L * 1024 * 1024;

    /// <summary>
    /// El ZIP puede pesar 50 MB y Kestrel acepta por omisión ~28.6 MB de cuerpo: se sube el límite
    /// SOLO en este endpoint (ZIP + margen para los encabezados multipart). El resto de la API conserva
    /// el límite por omisión.
    /// </summary>
    public const long LimiteCuerpo = TamanoMaximoZip + (1024 * 1024);

    public static RouteGroupBuilder MapProductosImagenesZip(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        admin.MapPost(ProductosEndpoints.Ruta + "/images/import", async Task<IResult> (
            IFormFile? archivo, SitioDbContext db, ProcesadorImagenes procesador, CancellationToken ct) =>
        {
            if (archivo is null || archivo.Length == 0)
            {
                return Problema("archivo_requerido", "Adjunta el ZIP con las imágenes en el campo 'archivo'.");
            }

            if (archivo.Length > TamanoMaximoZip)
            {
                return Problema("archivo_muy_grande", "El ZIP pesa más de 50 MB.");
            }

            using var memoria = new MemoryStream((int)archivo.Length);
            await archivo.CopyToAsync(memoria, ct);
            memoria.Position = 0;

            ZipArchive zip;
            try
            {
                zip = new ZipArchive(memoria, ZipArchiveMode.Read);
            }
            catch (InvalidDataException)
            {
                return Problema("zip_invalido", "El archivo no es un ZIP válido.");
            }

            using (zip)
            {
                List<ZipArchiveEntry> imagenes;
                try
                {
                    if (await RevisarAsync(zip, ct) is { } rechazo)
                    {
                        return rechazo;
                    }

                    imagenes = [.. zip.Entries.Where(e => !EsCarpeta(e) && !EsOculto(e))];
                }
                catch (InvalidDataException)
                {
                    return Problema("zip_invalido", "El ZIP está dañado.");
                }

                return TypedResults.Ok(await AsignarAsync(db, procesador, imagenes, ct));
            }
        })
        .DisableAntiforgery()
        .WithMetadata(new RequestSizeLimitAttribute(LimiteCuerpo))
        .WithFormOptions(multipartBodyLengthLimit: LimiteCuerpo)
        .WithTags("productos");

        return admin;
    }

    /// <summary>
    /// Revisa el ZIP completo antes de asignar nada: rutas, número de entradas, tamaños declarados y
    /// tamaños reales (se descomprime cada entrada en memoria con límite y se descarta).
    /// </summary>
    private static async Task<IResult?> RevisarAsync(ZipArchive zip, CancellationToken ct)
    {
        if (zip.Entries.Count > MaximoEntradas)
        {
            return Problema("demasiadas_entradas", $"El ZIP tiene más de {MaximoEntradas} archivos.");
        }

        if (zip.Entries.FirstOrDefault(e => !RutaSegura(e.FullName)) is { } insegura)
        {
            return Problema("ruta_insegura", $"El ZIP tiene una ruta no permitida: «{insegura.FullName}». Comprime solo las imágenes, sin rutas absolutas ni «..».");
        }

        if (zip.Entries.FirstOrDefault(e => e.Length > ValidadorImagen.TamanoMaximo) is { } grande)
        {
            return Problema("imagen_muy_grande", $"«{grande.FullName}» pesa más de 5 MB descomprimida.");
        }

        if (zip.Entries.Sum(e => e.Length) > TamanoMaximoDescomprimido)
        {
            return Problema("zip_sospechoso", "El contenido descomprimido pasa de 200 MB.");
        }

        // Los tamaños declarados pueden mentir: se cuentan los bytes reales con el mismo límite.
        long total = 0;
        foreach (var entrada in zip.Entries.Where(e => !EsCarpeta(e)))
        {
            var bytes = await LeerAsync(entrada, ct);
            if (bytes is null)
            {
                return Problema("zip_sospechoso", $"«{entrada.FullName}» se descomprime a más de lo que declara.");
            }

            total += bytes.Length;
            if (total > TamanoMaximoDescomprimido)
            {
                return Problema("zip_sospechoso", "El contenido descomprimido pasa de 200 MB.");
            }
        }

        return null;
    }

    private static async Task<ReporteImagenesZip> AsignarAsync(SitioDbContext db, ProcesadorImagenes procesador, List<ZipArchiveEntry> entradas, CancellationToken ct)
    {
        var productos = await db.Productos.AsNoTracking().Select(p => new { p.Id, p.Sku, p.CodigoBarras, p.Nombre }).ToListAsync(ct);
        var porSku = productos.ToDictionary(p => p.Sku, StringComparer.OrdinalIgnoreCase);
        var porCodigo = productos.Where(p => p.CodigoBarras is not null).ToDictionary(p => p.CodigoBarras!, StringComparer.Ordinal);

        var asignadas = 0;
        var agregadas = 0;
        var noEncontrados = new List<string>();
        var rechazadas = new List<ImagenRechazada>();

        foreach (var entrada in entradas)
        {
            var nombre = NombreSinExtension(entrada.FullName);
            var producto = porSku.GetValueOrDefault(nombre) ?? porCodigo.GetValueOrDefault(nombre);
            if (producto is null)
            {
                noEncontrados.Add(entrada.FullName);
                continue;
            }

            var bytes = (await LeerAsync(entrada, ct))!;
            var validacion = ValidadorImagen.Validar(bytes, UsoImagen.Producto);
            if (!validacion.Valida)
            {
                rechazadas.Add(new ImagenRechazada(entrada.FullName, validacion.Mensaje!));
                continue;
            }

            var actuales = await db.ProductoImagenes.Where(i => i.ProductoId == producto.Id).Select(i => new { i.Orden, i.EsPrincipal }).ToListAsync(ct);
            if (actuales.Count >= ProductoImagen.MaxPorProducto)
            {
                rechazadas.Add(new ImagenRechazada(entrada.FullName, $"El producto {producto.Sku} ya tiene {ProductoImagen.MaxPorProducto} imágenes."));
                continue;
            }

            string clave;
            try
            {
                clave = await procesador.ProcesarAsync(bytes, ProductosEndpoints.PrefijoImagenes, ct);
            }
            catch (InvalidOperationException)
            {
                rechazadas.Add(new ImagenRechazada(entrada.FullName, "No se pudo leer la imagen."));
                continue;
            }

            var esPrincipal = !actuales.Any(i => i.EsPrincipal);
            var orden = actuales.Count == 0 ? 1 : actuales.Max(i => i.Orden) + 1;
            var imagen = new ProductoImagen(producto.Id, clave, ProductosEndpoints.AltInicial(producto.Nombre), orden, esPrincipal, validacion.Ancho, validacion.Alto);
            db.ProductoImagenes.Add(imagen);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // API-018: si la BD no la acepta (p. ej. otra petición llenó la galería), no queda el archivo.
                db.Entry(imagen).State = EntityState.Detached;
                await procesador.BorrarAnteriorAsync(clave, CancellationToken.None);
                rechazadas.Add(new ImagenRechazada(entrada.FullName, "No se pudo guardar la imagen del producto."));
                continue;
            }

            db.Entry(imagen).State = EntityState.Detached;
            if (esPrincipal)
            {
                asignadas++;
            }
            else
            {
                agregadas++;
            }
        }

        return new ReporteImagenesZip(asignadas, agregadas, noEncontrados, rechazadas);
    }

    /// <summary>
    /// Zip slip: la ruta debe ser relativa, con "/" como separador y sin segmentos vacíos, "." ni "..";
    /// se rechazan "\", ":" (unidad de Windows) y caracteres de control.
    /// </summary>
    internal static bool RutaSegura(string ruta)
    {
        if (string.IsNullOrEmpty(ruta) || ruta.Any(c => c is '\\' or ':' || char.IsControl(c)) || ruta[0] == '/')
        {
            return false;
        }

        var segmentos = (ruta.EndsWith('/') ? ruta[..^1] : ruta).Split('/');
        return segmentos.All(s => s.Length > 0 && s is not "." and not "..");
    }

    private static bool EsCarpeta(ZipArchiveEntry e) => e.FullName.EndsWith('/');

    /// <summary>Archivos que agregan macOS y Windows al comprimir (<c>__MACOSX/</c>, <c>.DS_Store</c>, <c>Thumbs.db</c>).</summary>
    private static bool EsOculto(ZipArchiveEntry e) =>
        e.FullName.StartsWith("__MACOSX/", StringComparison.Ordinal) || e.Name.StartsWith('.') || e.Name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase);

    private static string NombreSinExtension(string ruta)
    {
        var nombre = ruta[(ruta.LastIndexOf('/') + 1)..];
        var punto = nombre.LastIndexOf('.');
        return (punto > 0 ? nombre[..punto] : nombre).Trim();
    }

    /// <summary>Descomprime en memoria; <c>null</c> si pasa de lo declarado o de 5 MB (zip bomb con tamaño falso).</summary>
    private static async Task<byte[]?> LeerAsync(ZipArchiveEntry entrada, CancellationToken ct)
    {
        var limite = Math.Min(entrada.Length, ValidadorImagen.TamanoMaximo);
        await using var flujo = await entrada.OpenAsync(ct);
        using var memoria = new MemoryStream();
        var buffer = new byte[81_920];
        int leidos;
        while ((leidos = await flujo.ReadAsync(buffer, ct)) > 0)
        {
            if (memoria.Length + leidos > limite)
            {
                return null;
            }

            memoria.Write(buffer, 0, leidos);
        }

        return memoria.ToArray();
    }

    private static ProblemHttpResult Problema(string code, string detail) => TypedResults.Problem(
        statusCode: StatusCodes.Status400BadRequest,
        title: "El ZIP no es válido.",
        detail: detail,
        extensions: new Dictionary<string, object?> { ["code"] = code });
}
