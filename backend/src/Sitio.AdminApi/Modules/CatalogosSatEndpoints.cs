using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Common;
using Sitio.Application.Empresas;
using Sitio.Domain.Empresas;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

public sealed record OpcionSat(string Clave, string Descripcion);

public sealed record ColoniaCp(string Asentamiento, string Tipo);

public sealed record CodigoPostalResponse(string Cp, string Municipio, string Estado, string? Ciudad, IReadOnlyList<ColoniaCp> Colonias);

/// <summary>
/// Catálogos del SAT para las listas dependientes del formulario de empresa (ADM-009, doc 04 §8):
/// régimen fiscal según el tipo de persona, y uso CFDI según tipo de persona y régimen.
/// </summary>
public static class CatalogosSatEndpoints
{
    public const int MaximoResultados = 20;

    private static bool TerminoInvalido(string? q, out string termino, out IResult error)
    {
        termino = Normalizar.Texto(q) ?? "";
        error = TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["q"] = ["Escribe al menos 2 caracteres."] },
            title: "Hay datos por corregir.");
        return termino.Length < 2;
    }

    public static RouteGroupBuilder MapCatalogosSat(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        var sat = admin.MapGroup("/catalogos/sat").WithTags("catalogos");

        // API-008: búsquedas para los formularios. Máximo 20, sin acentos, desde 2 caracteres.
        sat.MapGet("/prod-serv", async Task<IResult> (string? q, SitioDbContext db, CancellationToken ct) =>
        {
            if (TerminoInvalido(q, out var termino, out var error))
            {
                return error;
            }

            return TypedResults.Ok(await db.ClavesProdServ.AsNoTracking()
                .Where(c => c.Activa && (c.Clave.StartsWith(termino) || SitioDbContext.NormalizarNombre(c.Descripcion).Contains(SitioDbContext.NormalizarNombre(termino))))
                .OrderBy(c => c.Clave)
                .Take(MaximoResultados)
                .Select(c => new OpcionSat(c.Clave, c.Descripcion))
                .ToListAsync(ct));
        });

        sat.MapGet("/unidades", async Task<IResult> (string? q, SitioDbContext db, CancellationToken ct) =>
        {
            if (TerminoInvalido(q, out var termino, out var error))
            {
                return error;
            }

            var mayusculas = termino.ToUpperInvariant();
            return TypedResults.Ok(await db.ClavesUnidad.AsNoTracking()
                .Where(c => c.Activa && (c.Clave.StartsWith(mayusculas) || SitioDbContext.NormalizarNombre(c.Nombre).Contains(SitioDbContext.NormalizarNombre(termino))))
                .OrderBy(c => c.Clave)
                .Take(MaximoResultados)
                .Select(c => new OpcionSat(c.Clave, c.Nombre))
                .ToListAsync(ct));
        });

        admin.MapGet("/catalogos/cp/{cp}", async Task<IResult> (string cp, SitioDbContext db, CancellationToken ct) =>
        {
            if (cp.Length != 5 || !cp.All(char.IsAsciiDigit))
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["cp"] = ["El código postal tiene 5 dígitos."] },
                    title: "Hay datos por corregir.");
            }

            var filas = await db.CodigosPostales.AsNoTracking().Where(c => c.Cp == cp).OrderBy(c => c.Asentamiento).ToListAsync(ct);
            if (filas.Count == 0)
            {
                return ApiResults.NoEncontrado("Ese código postal no está en el catálogo.");
            }

            var f = filas[0];
            return TypedResults.Ok(new CodigoPostalResponse(cp, f.Municipio, f.Estado, f.Ciudad,
                [.. filas.Select(c => new ColoniaCp(c.Asentamiento, c.TipoAsentamiento))]));
        }).WithTags("catalogos");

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
