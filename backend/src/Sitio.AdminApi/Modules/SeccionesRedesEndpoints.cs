using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Catalogos;
using Sitio.Application.Common;
using Sitio.Application.Contenido;
using Sitio.Domain.Common;
using Sitio.Domain.Content;
using Sitio.Infrastructure.Persistence;
using static Sitio.AdminApi.Modules.ContenidoEndpoints;

namespace Sitio.AdminApi.Modules;

/// <summary>API-021 (secciones: listar, crear y editar) y API-027 (redes sociales del footer).</summary>
public static class SeccionesRedesEndpoints
{
    public static RouteGroupBuilder MapSeccionesYRedes(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        MapSecciones(admin.MapGroup("/sections").WithTags("contenido"));
        MapRedes(admin.MapGroup("/footer/social-links").WithTags("contenido"));
        return admin;
    }

    // ---------------- Secciones ----------------

    private static void MapSecciones(RouteGroupBuilder secciones)
    {
        secciones.MapGet("/", async (SitioDbContext db, CancellationToken ct) =>
        {
            var lista = await db.Sections.AsNoTracking().OrderBy(s => s.SortOrder)
                .Select(s => new
                {
                    Seccion = s,
                    Conteo = db.SectionImages.Count(i => i.SectionId == s.Id),
                    Miniatura = db.SectionImages.Where(i => i.SectionId == s.Id).OrderBy(i => i.SortOrder).Select(i => i.ImageKey).FirstOrDefault(),
                })
                .ToListAsync(ct);
            return TypedResults.Ok(lista.Select(x => new SeccionResumen(
                x.Seccion.Id, x.Seccion.SortOrder, x.Seccion.Title, Layouts.Texto(x.Seccion.Layout), x.Seccion.IsVisible,
                x.Conteo, x.Miniatura, Modificado(x.Seccion))));
        });

        secciones.MapGet("/{id:guid}", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
            await db.Sections.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct) is { } seccion
                ? TypedResults.Ok(await RespuestaAsync(db, seccion, [], ct))
                : ApiResults.NoEncontrado("La sección no existe."));

        // Se crea al final (orden consecutivo, RN-12). Sin imágenes no puede quedar visible (RN-11).
        secciones.MapPost("/", async (GuardarSeccion cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Sections.CountAsync(ct) >= Section.MaxSections)
            {
                throw new BusinessRuleException("limite_secciones", $"El sitio admite como máximo {Section.MaxSections} secciones.");
            }

            var orden = (await db.Sections.Select(s => (int?)s.SortOrder).MaxAsync(ct) ?? 0) + 1;
            var seccion = new Section(orden, Layouts.Parse(cmd.Layout)!.Value);
            var avisos = new List<string>();
            seccion.Editar(Normalizar.Texto(cmd.Title), Normalizar.Texto(cmd.Description), Layouts.Parse(cmd.Layout)!.Value,
                Visible(cmd.IsVisible, imagenes: 0, avisos));
            db.Sections.Add(seccion);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"{AdminEndpoints.Prefix}/sections/{seccion.Id}", await RespuestaAsync(db, seccion, avisos, ct));
        }).WithValidation<GuardarSeccion>();

        secciones.MapPut("/{id:guid}", async Task<IResult> (Guid id, GuardarSeccion cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Sections.SingleOrDefaultAsync(s => s.Id == id, ct) is not { } seccion)
            {
                return ApiResults.NoEncontrado("La sección no existe.");
            }

            var avisos = new List<string>();
            var imagenes = await db.SectionImages.CountAsync(i => i.SectionId == id, ct);
            seccion.Editar(Normalizar.Texto(cmd.Title), Normalizar.Texto(cmd.Description), Layouts.Parse(cmd.Layout)!.Value,
                Visible(cmd.IsVisible, imagenes, avisos));
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(await RespuestaAsync(db, seccion, avisos, ct));
        }).WithValidation<GuardarSeccion>();

        // API-023: mostrar exige al menos una imagen (RN-11); aquí es un 409, no un aviso.
        secciones.MapPost("/{id:guid}/visibility", async Task<IResult> (Guid id, CambiarVisibilidad cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Sections.SingleOrDefaultAsync(s => s.Id == id, ct) is not { } seccion)
            {
                return ApiResults.NoEncontrado("La sección no existe.");
            }

            if (cmd.Visible && !await db.SectionImages.AnyAsync(i => i.SectionId == id, ct))
            {
                throw new BusinessRuleException("seccion_sin_imagenes", "Agrega al menos una imagen antes de mostrar la sección.");
            }

            seccion.Editar(seccion.Title, seccion.Description, seccion.Layout, cmd.Visible);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(await RespuestaAsync(db, seccion, [], ct));
        });
    }

    private static bool Visible(bool pedida, int imagenes, List<string> avisos)
    {
        if (pedida && imagenes == 0)
        {
            avisos.Add(AvisosContenido.SeccionOcultaSinImagenes);
            return false;
        }

        return pedida;
    }

    internal static async Task<SeccionResponse> RespuestaAsync(SitioDbContext db, Section s, IReadOnlyList<string> avisos, CancellationToken ct)
    {
        var imagenes = await db.SectionImages.AsNoTracking().Where(i => i.SectionId == s.Id).OrderBy(i => i.SortOrder)
            .Select(i => new SeccionImagenResponse(i.Id, i.ImageKey, i.AltText, i.Caption, i.SortOrder, i.Width, i.Height))
            .ToListAsync(ct);
        return new SeccionResponse(s.Id, s.SortOrder, s.Title, s.Description, Layouts.Texto(s.Layout), s.IsVisible, imagenes, Modificado(s), avisos);
    }

    // ---------------- Redes sociales ----------------

    private static void MapRedes(RouteGroupBuilder redes)
    {
        redes.MapGet("/", async (SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok((await db.SocialLinks.AsNoTracking().OrderBy(l => l.SortOrder).ToListAsync(ct)).Select(l => Respuesta(l, []))));

        redes.MapPost("/", async (CrearRedSocial cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.SocialLinks.CountAsync(ct) >= SocialLink.MaxLinks)
            {
                throw new BusinessRuleException("limite_redes", $"El footer admite como máximo {SocialLink.MaxLinks} redes sociales.");
            }

            var red = Redes.Parse(cmd.Network)!.Value;
            var url = Normalizar.Texto(cmd.Url)!;
            var orden = (await db.SocialLinks.Select(l => (int?)l.SortOrder).MaxAsync(ct) ?? 0) + 1;
            var link = new SocialLink(red, url, orden, red == SocialNetwork.Otra ? Normalizar.Texto(cmd.Label) : null);
            link.Editar(url, link.Label, cmd.IsVisible);
            db.SocialLinks.Add(link);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"{AdminEndpoints.Prefix}/footer/social-links/{link.Id}", Respuesta(link, Avisos(red, url)));
        }).WithValidation<CrearRedSocial>();

        redes.MapPut("/{id:guid}", async Task<IResult> (Guid id, EditarRedSocial cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.SocialLinks.SingleOrDefaultAsync(l => l.Id == id, ct) is not { } link)
            {
                return ApiResults.NoEncontrado("La red social no existe.");
            }

            var label = link.Network == SocialNetwork.Otra ? Normalizar.Texto(cmd.Label) : null;
            if (link.Network == SocialNetwork.Otra && label is null)
            {
                return TypedResults.ValidationProblem(
                    new Dictionary<string, string[]> { ["label"] = ["La red \"otra\" necesita una etiqueta."] }, title: "Hay datos por corregir.");
            }

            var url = Normalizar.Texto(cmd.Url)!;
            link.Editar(url, label, cmd.IsVisible);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(link, Avisos(link.Network, url)));
        }).WithValidation<EditarRedSocial>();

        // Al borrar se recompactan los órdenes (1..N); el UNIQUE diferible permite moverlos en la misma transacción.
        redes.MapDelete("/{id:guid}", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
        {
            var todas = await db.SocialLinks.OrderBy(l => l.SortOrder).ToListAsync(ct);
            if (todas.SingleOrDefault(l => l.Id == id) is not { } link)
            {
                return ApiResults.NoEncontrado("La red social no existe.");
            }

            db.SocialLinks.Remove(link);
            var orden = 1;
            foreach (var resto in todas.Where(l => l.Id != id))
            {
                resto.CambiarOrden(orden++);
            }

            await db.SaveChangesAsync(ct);
            return TypedResults.NoContent();
        });

        redes.MapPut("/order", async (Reordenar cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var todas = await db.SocialLinks.ToListAsync(ct);
            if (!todas.Select(l => l.Id).ToHashSet().SetEquals(cmd.Ids!))
            {
                throw new BusinessRuleException("orden_incompleto", "Envía todas las redes, cada una una vez.");
            }

            for (var i = 0; i < cmd.Ids!.Count; i++)
            {
                todas.Single(l => l.Id == cmd.Ids[i]).CambiarOrden(i + 1);
            }

            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(todas.OrderBy(l => l.SortOrder).Select(l => Respuesta(l, [])));
        }).WithValidation<Reordenar>();
    }

    private static List<string> Avisos(SocialNetwork red, string url) =>
        Redes.DominioCoincide(red, url) ? [] : [AvisosContenido.DominioNoCoincide];

    private static RedSocialResponse Respuesta(SocialLink l, IReadOnlyList<string> avisos) =>
        new(l.Id, Redes.Texto(l.Network), l.Label, l.Url, l.SortOrder, l.IsVisible, avisos);
}
