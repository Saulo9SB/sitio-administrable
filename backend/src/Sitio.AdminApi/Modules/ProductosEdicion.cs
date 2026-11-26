using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sitio.AdminApi.Errors;
using Sitio.Application.Catalogos;
using Sitio.Application.Common;
using Sitio.Domain.Common;
using Sitio.Domain.Productos;
using Sitio.Infrastructure.Almacenamiento;
using Sitio.Infrastructure.Persistence;
using static Sitio.AdminApi.Modules.ContenidoEndpoints;

namespace Sitio.AdminApi.Modules;

/// <summary>
/// Edición y ciclo de vida del producto (<c>/api/admin/products/{id}</c>).
/// API-033: detalle (GET) y edición completa (PUT) con categorías, marcas y sugerencias SAT.
/// API-034: publicar (solo si está completo; si no, 409 <c>producto_incompleto</c> con <c>faltantes</c>).
/// API-035: desactivar, reactivar y descartar borradores (DELETE).
/// </summary>
public static class ProductosEdicion
{
    public static RouteGroupBuilder MapProductosEdicion(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        const string conId = ProductosEndpoints.Ruta + "/{id:guid}";

        admin.MapGet(conId, async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
            await DetalleAsync(db, id, ct) is { } detalle ? TypedResults.Ok(detalle) : NoExiste())
            .WithTags("productos");

        admin.MapPut(conId, async Task<IResult> (Guid id, EditarProducto cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var producto = await db.Productos.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (producto is null)
            {
                return NoExiste();
            }

            var actuales = await db.ProductoCategorias.Where(pc => pc.ProductoId == id).ToListAsync(ct);
            var marcasActuales = await db.ProductoMarcas.Where(pm => pm.ProductoId == id).ToListAsync(ct);
            var categoriaIds = cmd.CategoriaIds!;
            var principalId = cmd.CategoriaPrincipalId!.Value;
            var marcaIds = cmd.MarcaIds ?? [];

            // Las relaciones nuevas deben existir y estar activas; las que ya tenía se conservan aunque
            // hoy estén inactivas (la regla de publicación decide si la principal sirve).
            var categorias = await db.Categorias.AsNoTracking().Where(c => categoriaIds.Contains(c.Id)).ToListAsync(ct);
            var errorCategoria = categoriaIds.Any(c => categorias.All(x => x.Id != c))
                ? "Una de las categorías no existe."
                : categorias.Any(c => !c.Activa && actuales.All(a => a.CategoriaId != c.Id)) ? "No se puede asignar una categoría inactiva." : null;
            if (errorCategoria is not null)
            {
                return ErrorCampo("categoriaIds", errorCategoria);
            }

            var marcas = await db.Marcas.AsNoTracking().Where(m => marcaIds.Contains(m.Id)).ToListAsync(ct);
            var errorMarca = marcaIds.Any(m => marcas.All(x => x.Id != m))
                ? "Una de las marcas no existe."
                : marcas.Any(m => !m.Activa && marcasActuales.All(a => a.MarcaId != m.Id)) ? "No se puede asignar una marca inactiva." : null;
            if (errorMarca is not null)
            {
                return ErrorCampo("marcaIds", errorMarca);
            }

            var principal = categorias.Single(c => c.Id == principalId);
            var cambiaPrincipal = actuales.SingleOrDefault(a => a.EsPrincipal)?.CategoriaId != principalId;

            var nombre = Normalizar.Texto(cmd.Nombre)!;
            var slug = Normalizar.Texto(cmd.Slug) ?? producto.Slug;
            var codigoBarras = Normalizar.Texto(cmd.CodigoBarras);
            var clave = Normalizar.Texto(cmd.ClaveProdServ);
            var unidadId = cmd.UnidadMedidaId;
            var objeto = Normalizar.Texto(cmd.ObjetoImpuesto);
            var tasa = cmd.TasaIva;

            // D-38: la nueva categoría principal solo llena los datos SAT que quedaron vacíos.
            if (cambiaPrincipal)
            {
                clave ??= principal.ClaveProdServSugerida;
                unidadId ??= principal.UnidadMedidaSugeridaId;
                objeto ??= principal.ObjetoImpuestoSugerido;
                if (tasa is null && objeto != "01")
                {
                    tasa = principal.TasaIvaSugerida;
                }
            }

            if (objeto == "01")
            {
                tasa = null;
            }

            if (clave is not null && clave != producto.ClaveProdServ && !await db.ClavesProdServ.AnyAsync(c => c.Clave == clave, ct))
            {
                return ErrorCampo("claveProdServ", "La clave producto/servicio no está en el catálogo del SAT.");
            }

            if (unidadId is { } uid && uid != producto.UnidadMedidaId)
            {
                var unidad = await db.UnidadesMedida.AsNoTracking().SingleOrDefaultAsync(u => u.Id == uid, ct);
                if (unidad is null || !unidad.Activa)
                {
                    return ErrorCampo("unidadMedidaId", unidad is null ? "La unidad de medida no existe." : "La unidad de medida está inactiva.");
                }
            }

            if (codigoBarras is not null && await db.Productos.AnyAsync(p => p.Id != id && p.CodigoBarras == codigoBarras, ct))
            {
                throw new BusinessRuleException("codigo_barras_duplicado", "Ese código de barras ya es de otro producto.");
            }

            if (slug != producto.Slug && await db.Productos.AnyAsync(p => p.Id != id && p.Slug == slug, ct))
            {
                throw new BusinessRuleException("producto_slug_duplicado", "Ya existe un producto con ese slug.");
            }

            // RN-PR04: un producto publicado no puede quedar incompleto con la edición.
            if (producto.Estado == EstadoProducto.Publicado)
            {
                var tieneImagen = await db.ProductoImagenes.AnyAsync(i => i.ProductoId == id && i.EsPrincipal, ct);
                var faltantes = Faltantes(new Completitud
                {
                    SinPrecio = cmd.Precio is null,
                    SinCategoriaPrincipal = !principal.Activa,
                    SinClaveProdServ = clave is null,
                    SinUnidadMedida = unidadId is null,
                    SinObjetoImpuesto = objeto is null,
                    SinImagenPrincipal = !tieneImagen,
                });
                if (faltantes.Count > 0)
                {
                    return Incompleto(faltantes, "Un producto publicado no puede quedar incompleto. Completa los datos o desactívalo.");
                }
            }

            producto.Editar(nombre, slug, codigoBarras, Normalizar.Texto(cmd.DescripcionCorta), Normalizar.Texto(cmd.Descripcion),
                cmd.Precio, clave, unidadId, objeto, tasa, cmd.VenderEnLinea);

            await using var tx = await db.Database.BeginTransactionAsync(ct);

            // Paso 1: quitar lo que sale y la marca de principal anterior (el índice único no admite dos principales).
            db.ProductoCategorias.RemoveRange(actuales.Where(a => !categoriaIds.Contains(a.CategoriaId)));
            foreach (var anterior in actuales.Where(a => a.EsPrincipal && a.CategoriaId != principalId && categoriaIds.Contains(a.CategoriaId)))
            {
                anterior.MarcarPrincipal(false);
            }

            db.ProductoMarcas.RemoveRange(marcasActuales.Where(a => !marcaIds.Contains(a.MarcaId)));
            await db.SaveChangesAsync(ct);

            // Paso 2: la principal nueva, las categorías y marcas que llegan y el orden final.
            foreach (var categoriaId in categoriaIds)
            {
                var existente = actuales.SingleOrDefault(a => a.CategoriaId == categoriaId);
                if (existente is null)
                {
                    db.ProductoCategorias.Add(new ProductoCategoria(id, categoriaId, categoriaId == principalId));
                }
                else if (categoriaId == principalId && !existente.EsPrincipal)
                {
                    existente.MarcarPrincipal(true);
                }
            }

            for (var i = 0; i < marcaIds.Count; i++)
            {
                var existente = marcasActuales.SingleOrDefault(a => a.MarcaId == marcaIds[i]);
                if (existente is null)
                {
                    db.ProductoMarcas.Add(new ProductoMarca(id, marcaIds[i], i + 1));
                }
                else
                {
                    existente.CambiarOrden(i + 1);
                }
            }

            await db.SaveChangesAsync(ct);
            await RevisarRestriccionesDiferidasAsync(db, ct);
            await tx.CommitAsync(ct);

            return TypedResults.Ok(await DetalleAsync(db, id, ct));
        }).WithValidation<EditarProducto>().WithTags("productos");

        admin.MapPost(conId + "/publish", async Task<IResult> (Guid id, SitioDbContext db, TimeProvider reloj, CancellationToken ct) =>
        {
            var producto = await db.Productos.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (producto is null)
            {
                return NoExiste();
            }

            if (producto.Estado == EstadoProducto.Inactivo)
            {
                throw new BusinessRuleException("producto_inactivo", "El producto está inactivo; usa activar para volver a publicarlo.");
            }

            return await PublicarAsync(db, producto, reloj, ct);
        }).WithTags("productos");

        admin.MapPost(conId + "/activate", async Task<IResult> (Guid id, SitioDbContext db, TimeProvider reloj, CancellationToken ct) =>
        {
            var producto = await db.Productos.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (producto is null)
            {
                return NoExiste();
            }

            if (producto.Estado == EstadoProducto.Borrador)
            {
                throw new BusinessRuleException("producto_borrador", "El producto es un borrador; usa publicar.");
            }

            return await PublicarAsync(db, producto, reloj, ct);
        }).WithTags("productos");

        admin.MapPost(conId + "/deactivate", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
        {
            var producto = await db.Productos.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (producto is null)
            {
                return NoExiste();
            }

            if (producto.Estado != EstadoProducto.Inactivo)
            {
                producto.Desactivar();
                await db.SaveChangesAsync(ct);
            }

            return TypedResults.Ok(await DetalleAsync(db, id, ct));
        }).WithTags("productos");

        admin.MapDelete(conId, async Task<IResult> (Guid id, SitioDbContext db, ProcesadorImagenes procesador, CancellationToken ct) =>
        {
            var producto = await db.Productos.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (producto is null)
            {
                return NoExiste();
            }

            if (producto.Estado != EstadoProducto.Borrador)
            {
                throw new BusinessRuleException("solo_borrador", "Solo se descartan borradores; un producto publicado o inactivo se desactiva.");
            }

            // Las líneas de pedido no se filtran por sucursal: cualquier pedido del sistema lo impide.
            if (await db.LineasPedido.AnyAsync(l => l.ProductoId == id, ct))
            {
                throw new BusinessRuleException("producto_con_pedidos", "El producto aparece en pedidos y no se puede borrar.");
            }

            var claves = await db.ProductoImagenes.Where(i => i.ProductoId == id).Select(i => i.ImagenClave).ToListAsync(ct);
            db.Productos.Remove(producto);
            await db.SaveChangesAsync(ct);

            // Las imágenes se borran en cascada en la BD; los archivos, solo después de confirmar.
            foreach (var clave in claves)
            {
                await procesador.BorrarAnteriorAsync(clave, CancellationToken.None);
            }

            return TypedResults.NoContent();
        }).WithTags("productos");

        return admin;
    }

    /// <summary>API-034/API-035: publica (o reactiva) si está completo; si ya está publicado no cambia nada.</summary>
    private static async Task<IResult> PublicarAsync(SitioDbContext db, Producto producto, TimeProvider reloj, CancellationToken ct)
    {
        if (producto.Estado != EstadoProducto.Publicado)
        {
            var completitud = await ProductosLista.Filas(db).Where(f => f.Producto.Id == producto.Id).Select(f => f.Completitud).SingleAsync(ct);
            var faltantes = Faltantes(completitud);
            if (faltantes.Count > 0)
            {
                return Incompleto(faltantes, "Faltan datos para publicar el producto.");
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            producto.Publicar(reloj.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
            await RevisarRestriccionesDiferidasAsync(db, ct);
            await tx.CommitAsync(ct);
        }

        return TypedResults.Ok(await DetalleAsync(db, producto.Id, ct));
    }

    /// <summary>
    /// Nombres de los campos que impiden publicar, con las reglas de <c>ck_producto_publicable</c> y
    /// <c>ck_producto_publicado_categoria</c> (categoría principal activa), más la imagen principal.
    /// La tasa de IVA no cuenta: vacía = exento.
    /// </summary>
    public static IReadOnlyList<string> Faltantes(Completitud c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var lista = new List<string>();
        if (c.SinPrecio)
        {
            lista.Add("precio");
        }

        if (c.SinCategoriaPrincipal)
        {
            lista.Add("categoriaPrincipal");
        }

        if (c.SinClaveProdServ)
        {
            lista.Add("claveProdServ");
        }

        if (c.SinUnidadMedida)
        {
            lista.Add("unidadMedida");
        }

        if (c.SinObjetoImpuesto)
        {
            lista.Add("objetoImpuesto");
        }

        if (c.SinImagenPrincipal)
        {
            lista.Add("imagenPrincipal");
        }

        return lista;
    }

    /// <summary>
    /// Los triggers de categorías son diferidos (se revisan al confirmar). Se adelantan aquí para que su
    /// error llegue como <see cref="DbUpdateException"/> y <see cref="DbConstraintErrors"/> responda 409.
    /// </summary>
    internal static async Task RevisarRestriccionesDiferidasAsync(SitioDbContext db, CancellationToken ct)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync("SET CONSTRAINTS ALL IMMEDIATE", ct);
        }
        catch (PostgresException e)
        {
            throw new DbUpdateException(e.MessageText, e);
        }
    }

    internal static async Task<ProductoDetalle?> DetalleAsync(SitioDbContext db, Guid id, CancellationToken ct)
    {
        var fila = await ProductosLista.Filas(db).AsNoTracking().Where(f => f.Producto.Id == id).SingleOrDefaultAsync(ct);
        if (fila is null)
        {
            return null;
        }

        var p = fila.Producto;
        var categorias = await (
            from pc in db.ProductoCategorias.AsNoTracking()
            join c in db.Categorias.AsNoTracking() on pc.CategoriaId equals c.Id
            where pc.ProductoId == id
            orderby pc.EsPrincipal descending, c.Nombre
            select new CategoriaDeProducto(c.Id, c.Nombre, pc.EsPrincipal, c.Activa)).ToListAsync(ct);
        var marcas = await (
            from pm in db.ProductoMarcas.AsNoTracking()
            join m in db.Marcas.AsNoTracking() on pm.MarcaId equals m.Id
            where pm.ProductoId == id
            orderby pm.Orden
            select new MarcaDeProducto(m.Id, m.Nombre, pm.Orden, m.Activa)).ToListAsync(ct);
        var imagenes = await db.ProductoImagenes.AsNoTracking().Where(i => i.ProductoId == id).OrderBy(i => i.Orden)
            .Select(i => new ImagenDeProducto(i.Id, i.ImagenClave, i.TextoAlternativo, i.Orden, i.EsPrincipal, i.Ancho, i.Alto))
            .ToListAsync(ct);

        return new ProductoDetalle(p.Id, p.Sku, p.CodigoBarras, p.Nombre, p.Slug, Estado(p.Estado), p.DescripcionCorta, p.Descripcion,
            p.Precio, p.ClaveProdServ, p.UnidadMedidaId, p.ObjetoImpuesto, p.TasaIva, p.VenderEnLinea, p.PublishedAt,
            categorias, marcas, imagenes, Faltantes(fila.Completitud), Modificado(p));
    }

    internal static string Estado(EstadoProducto estado) => estado.ToString().ToLowerInvariant();

    internal static IResult NoExiste() => ApiResults.NoEncontrado("El producto no existe.");

    private static ValidationProblem ErrorCampo(string campo, string mensaje) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensaje] });

    private static ProblemHttpResult Incompleto(IReadOnlyList<string> faltantes, string detalle) => TypedResults.Problem(
        statusCode: StatusCodes.Status409Conflict,
        title: "La operación no se puede completar.",
        detail: detalle,
        extensions: new Dictionary<string, object?> { ["code"] = "producto_incompleto", ["faltantes"] = faltantes });
}

/// <summary>
/// API-034: qué le falta a un producto para publicarse. Clase con <c>init</c> (y no record posicional)
/// para que EF la traduzca dentro de la consulta y se pueda filtrar por cada campo (API-037).
/// </summary>
public sealed class Completitud
{
    public bool SinPrecio { get; init; }

    public bool SinCategoriaPrincipal { get; init; }

    public bool SinClaveProdServ { get; init; }

    public bool SinUnidadMedida { get; init; }

    public bool SinObjetoImpuesto { get; init; }

    public bool SinImagenPrincipal { get; init; }
}
