using Microsoft.EntityFrameworkCore;
using Sitio.Application.Empresas;
using Sitio.Domain.Empresas;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

public sealed record OpcionSat(string Clave, string Descripcion);

/// <summary>
/// Catálogos del SAT para las listas dependientes del formulario de empresa (ADM-009, doc 04 §8):
/// régimen fiscal según el tipo de persona, y uso CFDI según tipo de persona y régimen.
/// </summary>
public static class CatalogosSatEndpoints
{
    public static RouteGroupBuilder MapCatalogosSat(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        var sat = admin.MapGroup("/catalogos/sat").WithTags("catalogos");

        sat.MapGet("/regimen-fiscal", async (string? tipoPersona, SitioDbContext db, CancellationToken ct) =>
        {
            var tipo = TiposPersona.Parse(tipoPersona);
            return TypedResults.Ok(await db.RegimenesFiscales.AsNoTracking()
                .Where(r => tipo == null || (tipo == TipoPersona.Moral ? r.AplicaMoral : r.AplicaFisica))
                .OrderBy(r => r.Clave)
                .Select(r => new OpcionSat(r.Clave, r.Descripcion))
                .ToListAsync(ct));
        });

        sat.MapGet("/uso-cfdi", async (string? tipoPersona, string? regimen, SitioDbContext db, CancellationToken ct) =>
        {
            var tipo = TiposPersona.Parse(tipoPersona);
            return TypedResults.Ok(await db.UsosCfdi.AsNoTracking()
                .Where(u => tipo == null || (tipo == TipoPersona.Moral ? u.AplicaMoral : u.AplicaFisica))
                .Where(u => regimen == null || db.RegimenesFiscalesUsosCfdi.Any(x => x.RegimenFiscalClave == regimen && x.UsoCfdiClave == u.Clave))
                .OrderBy(u => u.Clave)
                .Select(u => new OpcionSat(u.Clave, u.Descripcion))
                .ToListAsync(ct));
        });

        return admin;
    }
}
