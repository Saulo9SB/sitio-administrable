using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Catalogos;
using Sitio.Application.Common;
using Sitio.Domain.Common;
using Sitio.Domain.Empresas;
using Sitio.Domain.Productos;
using Sitio.Infrastructure.Persistence;
using static Sitio.AdminApi.Modules.ContenidoEndpoints;

namespace Sitio.AdminApi.Modules;

/// <summary>
/// API-070 (marcas), API-011 (régimen capital) y API-029 (unidades de medida). Los duplicados
/// los detecta la BD (índices únicos) y llegan como 409 con su código (<see cref="DbConstraintErrors"/>).
/// </summary>
public static class CatalogosEndpoints
{
    public static RouteGroupBuilder MapCatalogos(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        MapMarcas(admin.MapGroup("/marcas").WithTags("marcas"));
        MapRegimenCapital(admin.MapGroup("/catalogos/regimen-capital").WithTags("catalogos"));
        MapUnidades(admin.MapGroup("/unidades-medida").WithTags("unidades"));
        return admin;
    }

    // ---------------- Marcas ----------------

    private static void MapMarcas(RouteGroupBuilder marcas)
    {
        marcas.MapGet("/", async (bool? activa, SitioDbContext db, CancellationToken ct) =>
        {
            var lista = await db.Marcas.AsNoTracking()
                .Where(m => activa == null || m.Activa == activa)
                .OrderBy(m => m.Orden).ThenBy(m => m.Nombre)
                .ToListAsync(ct);
            var conteos = await ConteosAsync(db, lista.Select(m => m.Id), ct);
            return TypedResults.Ok(lista.Select(m => Respuesta(m, conteos)));
        });

        marcas.MapGet("/{id:guid}", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
            await db.Marcas.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id, ct) is { } marca
                ? TypedResults.Ok(Respuesta(marca, await ConteosAsync(db, [id], ct)))
                : ApiResults.NoEncontrado("La marca no existe."));

        marcas.MapPost("/", async (GuardarMarca cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var (nombre, slug) = NombreYSlug(cmd);
            var orden = await db.Marcas.Select(m => (int?)m.Orden).MaxAsync(ct) is { } max ? max + 1 : 0;
            var marca = new Marca(nombre, slug, orden);
            db.Marcas.Add(marca);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"{AdminEndpoints.Prefix}/marcas/{marca.Id}", Respuesta(marca, []));
        }).WithValidation<GuardarMarca>();

        marcas.MapPut("/{id:guid}", async Task<IResult> (Guid id, GuardarMarca cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Marcas.SingleOrDefaultAsync(m => m.Id == id, ct) is not { } marca)
            {
                return ApiResults.NoEncontrado("La marca no existe.");
            }

            var (nombre, slug) = NombreYSlug(cmd);
            marca.Editar(nombre, slug);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(marca, await ConteosAsync(db, [id], ct)));
        }).WithValidation<GuardarMarca>();

        marcas.MapPatch("/{id:guid}/estado", async Task<IResult> (Guid id, CambiarEstado cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Marcas.SingleOrDefaultAsync(m => m.Id == id, ct) is not { } marca)
            {
                return ApiResults.NoEncontrado("La marca no existe.");
            }

            marca.CambiarEstado(cmd.Activo);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(marca, await ConteosAsync(db, [id], ct)));
        });

        marcas.MapPut("/orden", async Task<IResult> (Reordenar cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var todas = await db.Marcas.ToListAsync(ct);
            if (!todas.Select(m => m.Id).ToHashSet().SetEquals(cmd.Ids!))
            {
                throw new BusinessRuleException("orden_incompleto", "Envía todas las marcas, cada una una vez.");
            }

            for (var i = 0; i < cmd.Ids!.Count; i++)
            {
                todas.Single(m => m.Id == cmd.Ids[i]).CambiarOrden(i);
            }

            await db.SaveChangesAsync(ct);
            var conteos = await ConteosAsync(db, todas.Select(m => m.Id), ct);
            return TypedResults.Ok(todas.OrderBy(m => m.Orden).Select(m => Respuesta(m, conteos)));
        }).WithValidation<Reordenar>();
    }

    private static (string Nombre, string Slug) NombreYSlug(GuardarMarca cmd)
    {
        var nombre = Normalizar.Texto(cmd.Nombre)!;
        return (nombre, Normalizar.Texto(cmd.Slug) ?? Texto.Slug(nombre));
    }

    /// <summary>Productos con cada marca (total y publicados), para la lista y la confirmación al desactivar.</summary>
    private static async Task<Dictionary<Guid, (int Total, int Publicados)>> ConteosAsync(SitioDbContext db, IEnumerable<Guid> marcas, CancellationToken ct)
    {
        var ids = marcas.ToList();
        return (await db.ProductoMarcas.AsNoTracking()
                .Where(pm => ids.Contains(pm.MarcaId))
                .Select(pm => new { pm.MarcaId, Publicado = db.Productos.Any(p => p.Id == pm.ProductoId && p.Estado == EstadoProducto.Publicado) })
                .ToListAsync(ct))
            .GroupBy(x => x.MarcaId)
            .ToDictionary(g => g.Key, g => (g.Count(), g.Count(x => x.Publicado)));
    }

    private static MarcaResponse Respuesta(Marca m, Dictionary<Guid, (int Total, int Publicados)> conteos)
    {
        var (total, publicados) = conteos.GetValueOrDefault(m.Id);
        return new(m.Id, m.Nombre, m.Slug, m.Activa, m.Orden, m.LogoClave, m.LogoAlt, total, publicados, Modificado(m));
    }

    // ---------------- Régimen capital ----------------

    private static void MapRegimenCapital(RouteGroupBuilder regimenes)
    {
        regimenes.MapGet("/", async (bool? activo, SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok((await db.RegimenesCapital.AsNoTracking()
                .Where(r => activo == null || r.Activo == activo)
                .OrderBy(r => r.Orden).ThenBy(r => r.Abreviatura)
                .ToListAsync(ct)).Select(Respuesta)));

        regimenes.MapPost("/", async (GuardarRegimenCapital cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var orden = cmd.Orden ?? (await db.RegimenesCapital.Select(r => (int?)r.Orden).MaxAsync(ct) is { } max ? max + 1 : 0);
            var regimen = new RegimenCapital(Normalizar.Texto(cmd.Abreviatura)!, Normalizar.Texto(cmd.Descripcion)!, orden);
            db.RegimenesCapital.Add(regimen);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"{AdminEndpoints.Prefix}/catalogos/regimen-capital/{regimen.Id}", Respuesta(regimen));
        }).WithValidation<GuardarRegimenCapital>();

        regimenes.MapPut("/{id:guid}", async Task<IResult> (Guid id, GuardarRegimenCapital cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.RegimenesCapital.SingleOrDefaultAsync(r => r.Id == id, ct) is not { } regimen)
            {
                return ApiResults.NoEncontrado("El régimen capital no existe.");
            }

            regimen.Editar(Normalizar.Texto(cmd.Abreviatura)!, Normalizar.Texto(cmd.Descripcion)!, cmd.Orden ?? regimen.Orden);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(regimen));
        }).WithValidation<GuardarRegimenCapital>();

        regimenes.MapPatch("/{id:guid}/estado", async Task<IResult> (Guid id, CambiarEstado cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.RegimenesCapital.SingleOrDefaultAsync(r => r.Id == id, ct) is not { } regimen)
            {
                return ApiResults.NoEncontrado("El régimen capital no existe.");
            }

            regimen.CambiarEstado(cmd.Activo);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(regimen));
        });
    }

    private static RegimenCapitalResponse Respuesta(RegimenCapital r) =>
        new(r.Id, r.Abreviatura, r.Descripcion, r.Activo, r.Orden, Modificado(r));

    // ---------------- Unidades de medida ----------------

    private static void MapUnidades(RouteGroupBuilder unidades)
    {
        unidades.MapGet("/", async (bool? activa, SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok((await db.UnidadesMedida.AsNoTracking()
                .Where(u => activa == null || u.Activa == activa)
                .OrderBy(u => u.Nombre)
                .ToListAsync(ct)).Select(Respuesta)));

        unidades.MapPost("/", async (GuardarUnidadMedida cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var unidad = new UnidadMedida(
                Normalizar.Texto(cmd.Clave)!.ToUpperInvariant(), Normalizar.Texto(cmd.Nombre)!, Normalizar.Texto(cmd.Abreviatura)!,
                Normalizar.Texto(cmd.NombrePlural), Normalizar.Texto(cmd.ClaveUnidadSat)!.ToUpperInvariant(),
                cmd.AceptaDecimales, cmd.Decimales, cmd.CantidadMinima, cmd.Incremento);
            db.UnidadesMedida.Add(unidad);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"{AdminEndpoints.Prefix}/unidades-medida/{unidad.Id}", Respuesta(unidad));
        }).WithValidation<GuardarUnidadMedida>();

        unidades.MapPut("/{id:guid}", async Task<IResult> (Guid id, GuardarUnidadMedida cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.UnidadesMedida.SingleOrDefaultAsync(u => u.Id == id, ct) is not { } unidad)
            {
                return ApiResults.NoEncontrado("La unidad no existe.");
            }

            // RN-UM05: pasar de "acepta decimales" a "no" con existencias fraccionarias se valida
            // cuando exista la tabla de existencias (DB-023); hoy no hay existencias que revisar.
            unidad.Editar(
                Normalizar.Texto(cmd.Nombre)!, Normalizar.Texto(cmd.Abreviatura)!, Normalizar.Texto(cmd.NombrePlural),
                Normalizar.Texto(cmd.ClaveUnidadSat)!.ToUpperInvariant(),
                cmd.AceptaDecimales, cmd.Decimales, cmd.CantidadMinima, cmd.Incremento);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(unidad));
        }).WithValidation<GuardarUnidadMedida>();

        unidades.MapPatch("/{id:guid}/estatus", async Task<IResult> (Guid id, CambiarEstado cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.UnidadesMedida.SingleOrDefaultAsync(u => u.Id == id, ct) is not { } unidad)
            {
                return ApiResults.NoEncontrado("La unidad no existe.");
            }

            // RN-UM04: no se desactiva una unidad que usan productos publicados.
            if (!cmd.Activo && await db.Productos.AnyAsync(p => p.UnidadMedidaId == id && p.Estado == EstadoProducto.Publicado, ct))
            {
                throw new BusinessRuleException("unidad_en_uso", "La unidad la usan productos publicados; cámbiales la unidad primero.");
            }

            unidad.CambiarEstado(cmd.Activo);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(unidad));
        });
    }

    private static UnidadMedidaResponse Respuesta(UnidadMedida u) =>
        new(u.Id, u.Clave, u.Nombre, u.Abreviatura, u.NombrePlural, u.ClaveUnidadSat, u.AceptaDecimales, u.Decimales,
            u.CantidadMinima, u.Incremento, u.Activa, Modificado(u));
}
