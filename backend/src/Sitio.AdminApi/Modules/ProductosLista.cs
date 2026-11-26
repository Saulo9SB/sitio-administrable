using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Sitio.Application.Catalogos;
using Sitio.Application.Common;
using Sitio.Application.Configuracion;
using Sitio.Domain.Productos;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

/// <summary>
/// API-037: lista de productos del admin (<c>GET /api/admin/products</c>), paginada, con búsqueda por
/// nombre sin acentos, SKU o código de barras y filtros combinables (categoría, marca, estado, campo
/// faltante, agotado y pocas existencias). Las existencias son las de la sucursal del usuario (SEC-009);
/// el Administrador ve el total.
/// </summary>
public static class ProductosLista
{
    /// <summary>Valores de <c>falta</c>: los mismos nombres que devuelve <see cref="ProductosEdicion.Faltantes"/>.</summary>
    public static readonly IReadOnlyList<string> CamposFaltantes =
        ["precio", "categoriaPrincipal", "claveProdServ", "unidadMedida", "objetoImpuesto", "imagenPrincipal"];

    private static readonly Dictionary<string, EstadoProducto> Estados = new(StringComparer.Ordinal)
    {
        ["borrador"] = EstadoProducto.Borrador,
        ["publicado"] = EstadoProducto.Publicado,
        ["inactivo"] = EstadoProducto.Inactivo,
    };

    public static RouteGroupBuilder MapProductosLista(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        admin.MapGet(ProductosEndpoints.Ruta, async Task<IResult> (
            string? q, Guid? categoria, Guid? marca, string? estado, string? falta, bool? agotado, bool? pocas,
            int? pagina, int? tamano, SitioDbContext db, CancellationToken ct) =>
        {
            var consulta = Filas(db).AsNoTracking();

            if (Normalizar.Texto(estado) is { } textoEstado)
            {
                if (!Estados.TryGetValue(textoEstado.ToLowerInvariant(), out var valor))
                {
                    return Invalido("estado", "El estado es borrador, publicado o inactivo.");
                }

                consulta = consulta.Where(f => f.Producto.Estado == valor);
            }

            if (Normalizar.Texto(falta) is { } campo)
            {
                if (!CamposFaltantes.Contains(campo))
                {
                    return Invalido("falta", $"Usa uno de estos campos: {string.Join(", ", CamposFaltantes)}.");
                }

                consulta = campo switch
                {
                    "precio" => consulta.Where(f => f.Completitud.SinPrecio),
                    "categoriaPrincipal" => consulta.Where(f => f.Completitud.SinCategoriaPrincipal),
                    "claveProdServ" => consulta.Where(f => f.Completitud.SinClaveProdServ),
                    "unidadMedida" => consulta.Where(f => f.Completitud.SinUnidadMedida),
                    "objetoImpuesto" => consulta.Where(f => f.Completitud.SinObjetoImpuesto),
                    _ => consulta.Where(f => f.Completitud.SinImagenPrincipal),
                };
            }

            if (categoria is { } categoriaId)
            {
                consulta = consulta.Where(f => db.ProductoCategorias.Any(pc => pc.ProductoId == f.Producto.Id && pc.CategoriaId == categoriaId));
            }

            if (marca is { } marcaId)
            {
                consulta = consulta.Where(f => db.ProductoMarcas.Any(pm => pm.ProductoId == f.Producto.Id && pm.MarcaId == marcaId));
            }

            if (agotado is { } soloAgotados)
            {
                consulta = soloAgotados ? consulta.Where(f => f.Disponible <= 0) : consulta.Where(f => f.Disponible > 0);
            }

            if (pocas is { } soloPocas)
            {
                consulta = soloPocas
                    ? consulta.Where(f => f.Disponible > 0 && f.Minimo > 0 && f.Disponible <= f.Minimo)
                    : consulta.Where(f => !(f.Disponible > 0 && f.Minimo > 0 && f.Disponible <= f.Minimo));
            }

            if (Normalizar.Texto(q) is { } termino)
            {
                // Nombre sin acentos (índice trigram sobre normalizar_nombre), SKU en mayúsculas o código de barras.
                var mayusculas = termino.ToUpperInvariant();
                consulta = consulta.Where(f =>
                    SitioDbContext.NormalizarNombre(f.Producto.Nombre).Contains(SitioDbContext.NormalizarNombre(termino))
                    || f.Producto.Sku.Contains(mayusculas)
                    || (f.Producto.CodigoBarras != null && f.Producto.CodigoBarras.Contains(termino)));
            }

            var (numero, size) = Paginacion.Normalizar(pagina, tamano);
            var total = await consulta.CountAsync(ct);
            var filas = await consulta.OrderBy(f => f.Producto.Nombre).ThenBy(f => f.Producto.Id)
                .Skip((numero - 1) * size).Take(size)
                .ToListAsync(ct);
            var items = filas.Select(f => new ProductoResumen(f.Producto.Id, f.Producto.Sku, f.Producto.CodigoBarras, f.Producto.Nombre,
                ProductosEdicion.Estado(f.Producto.Estado), f.Producto.Precio, f.ImagenPrincipal, f.CategoriaPrincipalId, f.CategoriaPrincipal,
                f.Disponible, ProductosEdicion.Faltantes(f.Completitud), f.Producto.UpdatedAt)).ToList();
            return TypedResults.Ok(new Pagina<ProductoResumen>(items, total, numero, size));
        }).WithTags("productos");

        return admin;
    }

    /// <summary>
    /// Producto con lo que le falta para publicarse y sus existencias visibles. Es la única definición de
    /// "completo" en C#: la usan la lista, el detalle y publicar.
    /// </summary>
    internal static IQueryable<FilaProducto> Filas(SitioDbContext db) =>
        db.Productos.Select(p => new FilaProducto
        {
            Producto = p,
            Completitud = new Completitud
            {
                SinPrecio = p.Precio == null,
                SinCategoriaPrincipal = !db.ProductoCategorias.Any(pc => pc.ProductoId == p.Id && pc.EsPrincipal
                    && db.Categorias.Any(c => c.Id == pc.CategoriaId && c.Activa)),
                SinClaveProdServ = p.ClaveProdServ == null,
                SinUnidadMedida = p.UnidadMedidaId == null,
                SinObjetoImpuesto = p.ObjetoImpuesto == null,
                SinImagenPrincipal = !db.ProductoImagenes.Any(i => i.ProductoId == p.Id && i.EsPrincipal),
            },
            ImagenPrincipal = db.ProductoImagenes.Where(i => i.ProductoId == p.Id && i.EsPrincipal).Select(i => i.ImagenClave).FirstOrDefault(),
            CategoriaPrincipalId = db.ProductoCategorias.Where(pc => pc.ProductoId == p.Id && pc.EsPrincipal).Select(pc => (Guid?)pc.CategoriaId).FirstOrDefault(),
            CategoriaPrincipal = (
                from pc in db.ProductoCategorias
                join c in db.Categorias on pc.CategoriaId equals c.Id
                where pc.ProductoId == p.Id && pc.EsPrincipal
                select c.Nombre).FirstOrDefault(),
            // Existencias ya filtradas por la sucursal del usuario (filtro global SEC-009).
            Disponible = db.Existencias.Where(e => e.ProductoId == p.Id).Sum(e => (decimal?)(e.Stock - e.Reservado)) ?? 0,
            Minimo = db.Existencias.Where(e => e.ProductoId == p.Id).Sum(e => (decimal?)e.Minimo) ?? 0,
        });

    private static ValidationProblem Invalido(string campo, string mensaje) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensaje] });
}

/// <summary>API-037: renglón intermedio de la consulta de productos (se traduce a SQL).</summary>
public sealed class FilaProducto
{
    public required Producto Producto { get; init; }

    public required Completitud Completitud { get; init; }

    public string? ImagenPrincipal { get; init; }

    public Guid? CategoriaPrincipalId { get; init; }

    public string? CategoriaPrincipal { get; init; }

    public decimal Disponible { get; init; }

    public decimal Minimo { get; init; }
}
