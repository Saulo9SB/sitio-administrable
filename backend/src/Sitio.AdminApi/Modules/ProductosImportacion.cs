using System.Globalization;
using System.Security.Claims;
using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Security;
using Sitio.Application.Catalogos;
using Sitio.Application.Common;
using Sitio.Domain.Productos;
using Sitio.Domain.Seguridad;
using Sitio.Infrastructure.Persistence;
using static Sitio.Application.Catalogos.PlantillaProductos;

namespace Sitio.AdminApi.Modules;

/// <summary>
/// Importar y exportar el catálogo con la plantilla de <see cref="PlantillaProductos"/>.
/// API-038: <c>POST /api/admin/products/import?dryRun=true</c> lee un CSV o XLSX y devuelve un reporte
/// por fila sin guardar nada, con las mismas reglas que la edición (API-033). Sin <c>dryRun</c> guarda
/// las filas válidas (API-039, <see cref="GuardarAsync"/>).
/// API-046: <c>GET /api/admin/products/export?formato=csv|xlsx</c> descarga todos los productos con las
/// mismas columnas, neutralizando los textos que una hoja de cálculo tomaría como fórmula.
/// </summary>
public static partial class ProductosImportacion
{
    public const string ContentTypeCsv = "text/csv; charset=utf-8";
    public const string ContentTypeXlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>UTF-8 estricto: un archivo en otra codificación (p. ej. ANSI) se rechaza en vez de leerse con caracteres rotos.</summary>
    private static readonly UTF8Encoding Utf8Estricto = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Propiedad de <see cref="EditarProducto"/> (nombre del validador) → columna de la plantilla.</summary>
    private static readonly Dictionary<string, string> ColumnaPorPropiedad = new(StringComparer.OrdinalIgnoreCase)
    {
        ["nombre"] = Nombre,
        ["slug"] = Nombre,
        ["codigoBarras"] = CodigoBarras,
        ["descripcionCorta"] = DescripcionCorta,
        ["descripcion"] = Descripcion,
        ["precio"] = Precio,
        ["claveProdServ"] = ClaveProdServ,
        ["unidadMedidaId"] = Unidad,
        ["objetoImpuesto"] = ObjetoImpuesto,
        ["tasaIva"] = TasaIva,
        ["categoriaIds"] = Categorias,
        ["categoriaPrincipalId"] = Categorias,
        ["marcaIds"] = Marcas,
    };

    public static RouteGroupBuilder MapProductosImportacion(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        admin.MapPost(ProductosEndpoints.Ruta + "/import", async Task<IResult> (
            IFormFile? archivo, bool? dryRun, SitioDbContext db, IHojaCalculo hojas, IValidator<EditarProducto> validador,
            ICurrentUser usuario, ClaimsPrincipal principal, TimeProvider reloj, CancellationToken ct) =>
        {
            if (archivo is null || archivo.Length == 0)
            {
                return Problema("archivo_requerido", "Adjunta el archivo CSV o XLSX en el campo 'archivo'.");
            }

            if (archivo.Length > TamanoMaximoArchivo)
            {
                return Problema("archivo_muy_grande", "El archivo pesa más de 5 MB.");
            }

            using var memoria = new MemoryStream((int)archivo.Length);
            await archivo.CopyToAsync(memoria, ct);
            var bytes = memoria.ToArray();

            IReadOnlyList<FilaHoja> filas;
            try
            {
                filas = EsZip(bytes) ? hojas.LeerPrimeraHoja(new MemoryStream(bytes, writable: false)) : Csv.Leer(Utf8Estricto.GetString(bytes));
            }
            catch (InvalidDataException e)
            {
                return Problema("archivo_invalido", e.Message);
            }
            catch (DecoderFallbackException)
            {
                return Problema("archivo_invalido", "El CSV debe estar guardado en UTF-8 (en Excel: «CSV UTF-8 (delimitado por comas)»).");
            }

            var encabezado = filas.FirstOrDefault(f => !EstaVacia(f));
            var (indices, faltantes) = Encabezados(encabezado?.Celdas ?? []);
            if (faltantes.Count > 0)
            {
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "El archivo no tiene la plantilla esperada.",
                    detail: $"Faltan columnas: {string.Join(", ", faltantes)}.",
                    extensions: new Dictionary<string, object?> { ["code"] = "encabezados_faltantes", ["faltantes"] = faltantes });
            }

            var datos = filas.SkipWhile(f => f != encabezado).Skip(1).Where(f => !EstaVacia(f)).Select(f => Interpretar(f, indices)).ToList();
            var (reporte, preparadas) = await ValidarAsync(db, validador, datos, ct);
            if (dryRun == true)
            {
                return TypedResults.Ok(reporte);
            }

            var puedeExistencias = principal.HasClaim(ClaimsSitio.Permiso, Permisos.InventarioAjustar);
            return TypedResults.Ok(await GuardarAsync(db, reporte, preparadas, puedeExistencias, usuario.UserName ?? "system", reloj, ct));
        })
        // Igual que el alta de producto: el formulario multipart se protege con el CSRF del grupo (SEC-012).
        .DisableAntiforgery()
        .WithTags("productos");

        admin.MapGet(ProductosEndpoints.Ruta + "/export", async Task<IResult> (
            string? formato, SitioDbContext db, IHojaCalculo hojas, TimeProvider reloj, CancellationToken ct) =>
        {
            var tipo = Normalizar.Texto(formato)?.ToLowerInvariant() ?? "csv";
            if (tipo is not ("csv" or "xlsx"))
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["formato"] = ["Usa csv o xlsx."] });
            }

            var filas = new List<IReadOnlyList<object?>> { Columnas.Cast<object?>().ToList() };
            filas.AddRange((await ParaExportarAsync(db, ct)).Select(Celdas));
            var nombre = $"productos-{reloj.GetUtcNow().ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.{tipo}";

            if (tipo == "xlsx")
            {
                return TypedResults.File(hojas.Escribir("productos", filas), ContentTypeXlsx, nombre);
            }

            // Con BOM: así Excel abre el CSV como UTF-8 y respeta los acentos.
            var csv = Csv.Escribir(filas.Select(f => (IReadOnlyList<string?>)[.. f.Select(PlantillaProductos.Texto)]));
            return TypedResults.File([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(csv)], ContentTypeCsv, nombre);
        }).WithTags("productos");

        return admin;
    }

    /// <summary>XLSX es un ZIP: empieza con la firma <c>PK\x03\x04</c>.</summary>
    private static bool EsZip(byte[] bytes) => bytes.Length >= 4 && bytes[0] == 0x50 && bytes[1] == 0x4B && bytes[2] == 0x03 && bytes[3] == 0x04;

    /// <summary>API-046: todos los productos (cualquier estado), por SKU, con la categoría principal primero.</summary>
    private static async Task<List<ProductoExportado>> ParaExportarAsync(SitioDbContext db, CancellationToken ct)
    {
        var productos = await db.Productos.AsNoTracking().OrderBy(p => p.Sku)
            .Select(p => new
            {
                p.Id, p.Sku, p.CodigoBarras, p.Nombre, p.DescripcionCorta, p.Descripcion, p.Precio, p.ClaveProdServ,
                p.ObjetoImpuesto, p.TasaIva, p.VenderEnLinea, p.Estado,
                Unidad = db.UnidadesMedida.Where(u => u.Id == p.UnidadMedidaId).Select(u => u.Clave).FirstOrDefault(),
            })
            .ToListAsync(ct);
        var categorias = (await (
            from pc in db.ProductoCategorias.AsNoTracking()
            join c in db.Categorias.AsNoTracking() on pc.CategoriaId equals c.Id
            orderby pc.EsPrincipal descending, c.Nombre
            select new { pc.ProductoId, c.Nombre }).ToListAsync(ct)).ToLookup(x => x.ProductoId, x => x.Nombre);
        var marcas = (await (
            from pm in db.ProductoMarcas.AsNoTracking()
            join m in db.Marcas.AsNoTracking() on pm.MarcaId equals m.Id
            orderby pm.Orden
            select new { pm.ProductoId, m.Nombre }).ToListAsync(ct)).ToLookup(x => x.ProductoId, x => x.Nombre);

        return [.. productos.Select(p => new ProductoExportado(p.Sku, p.CodigoBarras, p.Nombre, p.DescripcionCorta, p.Descripcion, p.Precio,
            p.Unidad, p.ClaveProdServ, p.ObjetoImpuesto, p.TasaIva, [.. categorias[p.Id]], [.. marcas[p.Id]], p.VenderEnLinea, p.Estado))];
    }

    /// <summary>
    /// API-038: revisa cada fila con las reglas de la edición (API-033): el validador de <see cref="EditarProducto"/>
    /// más lo que pide la BD (SKU, categorías y marcas existentes y activas, unidad, clave SAT, código de
    /// barras y nombre únicos, también dentro del archivo). Todo se carga con pocas consultas, no una por fila.
    /// </summary>
    private static async Task<(ReporteImportacion Reporte, List<FilaPreparada> Preparadas)> ValidarAsync(
        SitioDbContext db, IValidator<EditarProducto> validador, List<FilaProductoImportada> filas, CancellationToken ct)
    {
        var productos = await db.Productos.AsNoTracking()
            .Select(p => new Existente(p.Id, p.Sku, p.CodigoBarras, p.Nombre, p.Estado, p.ClaveProdServ, p.UnidadMedidaId))
            .ToListAsync(ct);
        var porSku = productos.ToDictionary(p => p.Sku, StringComparer.OrdinalIgnoreCase);
        var porCodigo = productos.Where(p => p.CodigoBarras is not null).ToDictionary(p => p.CodigoBarras!, p => p.Id, StringComparer.Ordinal);
        var porNombre = productos.Where(p => p.Estado != EstadoProducto.Inactivo).ToLookup(p => ClaveNombre(p.Nombre), p => p.Id, StringComparer.Ordinal);
        var categorias = (await db.Categorias.AsNoTracking()
            .Select(c => new { c.Id, c.Nombre, c.Slug, c.Activa, c.ClaveProdServSugerida, c.UnidadMedidaSugeridaId, c.ObjetoImpuestoSugerido })
            .ToListAsync(ct))
            .Select(c => new Referencia(c.Id, ClaveNombre(c.Nombre), c.Slug, c.Activa, c.ClaveProdServSugerida, c.UnidadMedidaSugeridaId, c.ObjetoImpuestoSugerido))
            .ToList();
        var marcas = (await db.Marcas.AsNoTracking().Select(m => new { m.Id, m.Nombre, m.Slug, m.Activa }).ToListAsync(ct))
            .Select(m => new Referencia(m.Id, ClaveNombre(m.Nombre), m.Slug, m.Activa, null, null, null))
            .ToList();
        var unidades = await db.UnidadesMedida.AsNoTracking().Select(u => new { u.Id, u.Clave, u.Activa }).ToListAsync(ct);

        var clavesArchivo = filas.Select(f => f.ClaveProdServ).OfType<string>().Distinct().ToList();
        var clavesSat = (await db.ClavesProdServ.AsNoTracking().Where(c => clavesArchivo.Contains(c.Clave)).Select(c => c.Clave).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);

        var ids = filas.Select(f => f.Sku is { } s && porSku.TryGetValue(s, out var p) ? p.Id : (Guid?)null).OfType<Guid>().Distinct().ToList();
        var categoriasActuales = (await db.ProductoCategorias.AsNoTracking().Where(pc => ids.Contains(pc.ProductoId))
            .Select(pc => new { pc.ProductoId, pc.CategoriaId }).ToListAsync(ct)).ToLookup(x => x.ProductoId, x => x.CategoriaId);
        var marcasActuales = (await db.ProductoMarcas.AsNoTracking().Where(pm => ids.Contains(pm.ProductoId))
            .Select(pm => new { pm.ProductoId, pm.MarcaId }).ToListAsync(ct)).ToLookup(x => x.ProductoId, x => x.MarcaId);

        var skuRepetidos = Repetidos(filas.Select(f => f.Sku), StringComparer.OrdinalIgnoreCase);
        var codigosRepetidos = Repetidos(filas.Select(f => f.CodigoBarras), StringComparer.Ordinal);
        var nombresRepetidos = Repetidos(filas.Where(f => f.Estado != EstadoProducto.Inactivo).Select(f => f.Nombre is null ? null : ClaveNombre(f.Nombre)), StringComparer.Ordinal);

        // API-039: la existencia inicial entra al A01 (el que vende en línea) de una sucursal activa.
        var principales = filas.Any(f => f.ExistenciaInicial is not null)
            ? await (from s in db.Sucursales.AsNoTracking()
                     join a in db.Almacenes.AsNoTracking() on s.Id equals a.SucursalId
                     where s.Activa && a.EsPrincipal && a.Activo
                     select new AlmacenPrincipal(s.Abreviatura, a.Id)).ToListAsync(ct)
            : [];

        var reporte = new List<FilaReporteImportacion>(filas.Count);
        var preparadas = new List<FilaPreparada>(filas.Count);
        foreach (var f in filas)
        {
            var errores = new List<ErrorImportacion>(f.Errores);
            void Error(string columna, string mensaje)
            {
                if (!errores.Any(e => e.Columna == columna && e.Mensaje == mensaje))
                {
                    errores.Add(new ErrorImportacion(columna, mensaje));
                }
            }

            Existente? existente = null;
            if (f.Sku is { } sku)
            {
                if (!porSku.TryGetValue(sku, out existente))
                {
                    Error(Sku, "No existe un producto con ese SKU. Déjalo vacío para dar de alta uno nuevo (el SKU lo asigna el sistema).");
                }
                else if (skuRepetidos.Contains(sku))
                {
                    Error(Sku, "El SKU está repetido en el archivo.");
                }
            }

            // Las categorías y marcas nuevas deben existir y estar activas; las que el producto ya tiene se
            // aceptan aunque estén inactivas (misma regla que el PUT de API-033).
            var categoriaIds = Resolver(f.Categorias, categorias, existente is null ? [] : [.. categoriasActuales[existente.Id]], "categoría", m => Error(Categorias, m));
            var marcaIds = Resolver(f.Marcas, marcas, existente is null ? [] : [.. marcasActuales[existente.Id]], "marca", m => Error(Marcas, m));

            Guid? unidadId = null;
            if (f.Unidad is { } claveUnidad)
            {
                var unidad = unidades.FirstOrDefault(u => string.Equals(u.Clave, claveUnidad, StringComparison.OrdinalIgnoreCase));
                if (unidad is null)
                {
                    Error(Unidad, "La unidad de medida no existe (usa su clave, p. ej. PZA).");
                }
                else if (!unidad.Activa && unidad.Id != existente?.UnidadMedidaId)
                {
                    Error(Unidad, "La unidad de medida está inactiva.");
                }
                else
                {
                    unidadId = unidad.Id;
                }
            }

            if (f.ClaveProdServ is { Length: 8 } clave && clave.All(char.IsAsciiDigit) && clave != existente?.ClaveProdServ && !clavesSat.Contains(clave))
            {
                Error(ClaveProdServ, "La clave producto/servicio no está en el catálogo del SAT.");
            }

            var cmd = new EditarProducto(f.Nombre, null, f.CodigoBarras, f.DescripcionCorta, f.Descripcion, f.Precio, f.ClaveProdServ, unidadId,
                f.ObjetoImpuesto, f.TasaIva, f.VenderEnLinea, categoriaIds, categoriaIds.Count > 0 ? categoriaIds[0] : null, marcaIds);
            foreach (var e in (await validador.ValidateAsync(cmd, ct)).Errors)
            {
                var columna = ColumnaPorPropiedad.GetValueOrDefault(e.PropertyName, e.PropertyName);
                if (!(e.PropertyName.Equals("categoriaPrincipalId", StringComparison.OrdinalIgnoreCase) && errores.Any(x => x.Columna == Categorias)))
                {
                    Error(columna, e.ErrorMessage);
                }
            }

            if (f.CodigoBarras is { } codigo)
            {
                if (porCodigo.TryGetValue(codigo, out var duenoCodigo) && duenoCodigo != existente?.Id)
                {
                    Error(CodigoBarras, "Ese código de barras ya es de otro producto.");
                }
                else if (codigosRepetidos.Contains(codigo))
                {
                    Error(CodigoBarras, "El código de barras está repetido en el archivo.");
                }
            }

            if (f.Nombre is { } nombre && f.Estado != EstadoProducto.Inactivo)
            {
                var claveNombre = ClaveNombre(nombre);
                if (porNombre[claveNombre].Any(id => id != existente?.Id))
                {
                    Error(Nombre, "Ya existe un producto con ese nombre.");
                }
                else if (nombresRepetidos.Contains(claveNombre))
                {
                    Error(Nombre, "El nombre está repetido en el archivo.");
                }
            }

            if (f.Estado == EstadoProducto.Publicado)
            {
                RevisarPublicable(f, categorias.FirstOrDefault(c => categoriaIds.Count > 0 && c.Id == categoriaIds[0]), unidadId, errores, Error);
            }

            var almacenId = AlmacenDeExistencia(f, existente is not null, principales, Error);

            reporte.Add(new FilaReporteImportacion(f.Fila, errores.Count == 0, errores));
            if (errores.Count == 0)
            {
                preparadas.Add(new FilaPreparada(f, existente?.Id, cmd, categoriaIds, marcaIds, almacenId));
            }
        }

        var validas = reporte.Count(r => r.Valida);
        return (new ReporteImportacion(reporte.Count, validas, reporte.Count - validas, reporte), preparadas);
    }

    /// <summary>
    /// API-039: almacén donde entra la existencia inicial, o <c>null</c> si la fila no trae (o trae 0).
    /// Solo aplica a productos nuevos: para uno existente se usa una entrada de inventario (API-042).
    /// </summary>
    private static Guid? AlmacenDeExistencia(FilaProductoImportada f, bool existe, List<AlmacenPrincipal> principales, Action<string, string> error)
    {
        if (f.ExistenciaInicial is not { } cantidad || cantidad == 0)
        {
            return null;
        }

        if (cantidad < 0)
        {
            error(ExistenciaInicial, "La existencia inicial no puede ser negativa.");
            return null;
        }

        if (existe)
        {
            error(ExistenciaInicial, "La existencia inicial solo se captura al dar de alta (SKU vacío); para un producto existente registra una entrada de inventario.");
            return null;
        }

        if (f.Sucursal is { } abreviatura)
        {
            var coincidencias = principales.Where(p => string.Equals(p.Sucursal, abreviatura, StringComparison.OrdinalIgnoreCase)).ToList();
            if (coincidencias.Count != 1)
            {
                error(Sucursal, coincidencias.Count == 0
                    ? $"No hay una sucursal activa con la abreviatura «{abreviatura}»."
                    : $"Hay varias sucursales activas con la abreviatura «{abreviatura}».");
                return null;
            }

            return coincidencias[0].AlmacenId;
        }

        if (principales.Count != 1)
        {
            error(Sucursal, principales.Count == 0
                ? "No hay una sucursal activa donde registrar la existencia inicial."
                : "Escribe la abreviatura de la sucursal donde entra la existencia inicial.");
            return null;
        }

        return principales[0].AlmacenId;
    }

    /// <summary>
    /// API-034 aplicado a la fila: para publicar hacen falta precio, clave SAT, unidad y objeto de impuesto
    /// (los SAT vacíos los llena la categoría principal, D-38). La imagen principal se revisa al guardar (API-039).
    /// </summary>
    private static void RevisarPublicable(FilaProductoImportada f, Referencia? principal, Guid? unidadId, List<ErrorImportacion> errores, Action<string, string> error)
    {
        const string Mensaje = "Para publicar el producto hace falta este dato.";
        var faltan = new List<string>();
        if (f.Precio is null)
        {
            faltan.Add(Precio);
        }

        if ((f.ClaveProdServ ?? principal?.ClaveProdServSugerida) is null)
        {
            faltan.Add(ClaveProdServ);
        }

        if ((unidadId ?? principal?.UnidadMedidaSugeridaId) is null)
        {
            faltan.Add(Unidad);
        }

        if ((f.ObjetoImpuesto ?? principal?.ObjetoImpuestoSugerido) is null)
        {
            faltan.Add(ObjetoImpuesto);
        }

        foreach (var columna in faltan.Where(c => errores.All(e => e.Columna != c)))
        {
            error(columna, Mensaje);
        }
    }

    /// <summary>
    /// Nombres o slugs → ids, en orden. Si uno no se puede usar, reporta el error y deja un id de relleno
    /// para que el validador no repita "elige al menos una categoría".
    /// </summary>
    private static List<Guid> Resolver(IReadOnlyList<string> valores, List<Referencia> catalogo, HashSet<Guid> actuales, string tipo, Action<string> error)
    {
        var ids = new List<Guid>(valores.Count);
        foreach (var valor in valores)
        {
            var clave = ClaveNombre(valor);
            var coincidencias = catalogo.Where(r => r.Slug.Equals(valor, StringComparison.OrdinalIgnoreCase) || r.ClaveNombre == clave).ToList();
            var usables = coincidencias.Where(r => r.Activa || actuales.Contains(r.Id)).ToList();
            var mensaje = coincidencias.Count == 0 ? $"La {tipo} «{valor}» no existe."
                : usables.Count == 0 ? $"La {tipo} «{valor}» está inactiva."
                : usables.Count > 1 ? $"Hay varias {tipo}s que coinciden con «{valor}»; usa su slug."
                : null;
            if (mensaje is null)
            {
                ids.Add(usables[0].Id);
            }
            else
            {
                error(mensaje);
                ids.Add(Guid.NewGuid());
            }
        }

        return ids;
    }

    private static HashSet<string> Repetidos(IEnumerable<string?> valores, StringComparer comparador) =>
        valores.OfType<string>().GroupBy(v => v, comparador).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(comparador);

    private static ProblemHttpResult Problema(string code, string detail, string title = "El archivo no es válido.") => TypedResults.Problem(
        statusCode: StatusCodes.Status400BadRequest,
        title: title,
        detail: detail,
        extensions: new Dictionary<string, object?> { ["code"] = code });

    private sealed record AlmacenPrincipal(string Sucursal, Guid AlmacenId);

    /// <summary>API-039: fila válida con todo resuelto (ids de categorías, marcas y unidad) lista para guardar.</summary>
    private sealed record FilaPreparada(
        FilaProductoImportada Fila, Guid? ProductoId, EditarProducto Cmd, List<Guid> CategoriaIds, List<Guid> MarcaIds, Guid? AlmacenId);

    private sealed record Existente(Guid Id, string Sku, string? CodigoBarras, string Nombre, EstadoProducto Estado, string? ClaveProdServ, Guid? UnidadMedidaId);

    private sealed record Referencia(Guid Id, string ClaveNombre, string Slug, bool Activa,
        string? ClaveProdServSugerida, Guid? UnidadMedidaSugeridaId, string? ObjetoImpuestoSugerido);
}
