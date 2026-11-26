using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Common;
using Sitio.Application.Contenido;
using Sitio.Domain.Common;
using Sitio.Domain.Content;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

/// <summary>API-019 (Home) y API-026 (footer, campos fijos). Registros únicos: solo GET y PUT.</summary>
public static class ContenidoEndpoints
{
    public static RouteGroupBuilder MapContenido(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        admin.MapGet("/home", async (SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok(Respuesta(await db.SiteSettings.AsNoTracking().SingleAsync(ct))))
            .WithTags("contenido");

        admin.MapPut("/home", async (ActualizarHome cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var home = await db.SiteSettings.SingleAsync(ct);
            home.Actualizar(Normalizar.Texto(cmd.Title)!, Normalizar.Texto(cmd.Objective)!);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(home));
        }).WithValidation<ActualizarHome>().WithTags("contenido");

        admin.MapGet("/footer", async (SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok(Respuesta(await db.FooterSettings.AsNoTracking().SingleAsync(ct))))
            .WithTags("contenido");

        admin.MapPut("/footer", async (ActualizarFooter cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var footer = await db.FooterSettings.SingleAsync(ct);
            footer.Actualizar(
                Normalizar.Texto(cmd.Tagline), Normalizar.Digitos(cmd.Phone), Normalizar.Texto(cmd.Email),
                Normalizar.Texto(cmd.Address), Normalizar.Texto(cmd.MapsUrl), Normalizar.Digitos(cmd.WhatsappNumber),
                Normalizar.Texto(cmd.WhatsappMessage), Normalizar.Texto(cmd.BusinessHours),
                Normalizar.Texto(cmd.CopyrightName), Normalizar.Texto(cmd.PrivacyNotice));
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(footer));
        }).WithValidation<ActualizarFooter>().WithTags("contenido");

        return admin;
    }

    internal static Modificacion Modificado(AuditableEntity e) => new(e.UpdatedAt, e.UpdatedBy);

    internal static HomeResponse Respuesta(SiteSettings s) =>
        new(s.Title, s.Objective, s.HeroImageKey, s.HeroImageAlt, Modificado(s));

    private static FooterResponse Respuesta(FooterSettings f) =>
        new(f.LogoImageKey, f.LogoAlt, f.Tagline, f.Phone, f.Email, f.Address, f.MapsUrl, f.WhatsappNumber,
            f.WhatsappMessage, f.BusinessHours, f.CopyrightName, f.PrivacyNotice, Modificado(f));
}
