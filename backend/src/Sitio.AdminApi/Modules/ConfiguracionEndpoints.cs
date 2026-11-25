using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Common;
using Sitio.Application.Configuracion;
using Sitio.Domain.Tema;
using Sitio.Domain.Tienda;
using Sitio.Infrastructure.Persistence;
using static Sitio.AdminApi.Modules.ContenidoEndpoints;

namespace Sitio.AdminApi.Modules;

/// <summary>API-068 (tema) y API-047 (configuración de tienda).</summary>
public static class ConfiguracionEndpoints
{
    public static RouteGroupBuilder MapConfiguracion(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        // ---- Tema: el backend solo guarda dos colores; la escala la calcula @sitio/tema.
        admin.MapGet("/tema", async (SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await TemaAsync(db, ct))).WithTags("tema");

        admin.MapGet("/tema/paletas", async (SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await db.PaletasTema.AsNoTracking().OrderBy(p => p.Orden).ThenBy(p => p.Nombre)
                .Select(p => new PaletaResponse(p.Id, p.Clave, p.Nombre, p.ColorMarca, p.ColorAcento, p.EsPredefinida))
                .ToListAsync(ct))).WithTags("tema");

        admin.MapPut("/tema", async Task<IResult> (ActualizarTema cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var tema = await db.TemaConfiguracion.SingleAsync(ct);
            if (cmd.PaletaId is { } paletaId)
            {
                if (!await db.PaletasTema.AnyAsync(p => p.Id == paletaId, ct))
                {
                    return ApiResults.NoEncontrado("La paleta no existe.");
                }

                tema.ElegirPaleta(paletaId);
            }
            else
            {
                tema.Personalizar(Normalizar.Color(cmd.Personalizada!.ColorMarca)!, Normalizar.Color(cmd.Personalizada.ColorAcento)!);
            }

            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(await TemaAsync(db, ct));
        }).WithValidation<ActualizarTema>().WithTags("tema");

        // ---- Tienda
        admin.MapGet("/store-settings", async (SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await TiendaAsync(db, ct))).WithTags("tienda");

        admin.MapPut("/store-settings", async (ActualizarStoreSettings cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var tienda = await db.StoreSettings.SingleAsync(ct);
            tienda.Actualizar(
                cmd.TiendaAbierta,
                Normalizar.Texto(cmd.MensajeCerrada),
                cmd.Spei is null ? null : Normalizar.Texto(cmd.Spei.Banco),
                cmd.Spei is null ? null : Normalizar.Texto(cmd.Spei.Titular),
                cmd.Spei is null ? null : Normalizar.Digitos(cmd.Spei.Clabe),
                Normalizar.Digitos(cmd.WhatsappPedidos),
                cmd.UmbralPocasExistencias,
                cmd.LimitePedidosPorIp);

            var metodos = await db.MetodosPago.ToListAsync(ct);
            foreach (var config in cmd.MetodosPago!)
            {
                var clave = MetodosPago.Parse(config.Clave)!.Value;
                metodos.Single(m => m.Clave == clave).Configurar(config.Activo, config.VencimientoMinutos);
            }

            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(await TiendaAsync(db, ct));
        }).WithValidation<ActualizarStoreSettings>().WithTags("tienda");

        return admin;
    }

    private static async Task<TemaResponse> TemaAsync(SitioDbContext db, CancellationToken ct)
    {
        var tema = await db.TemaConfiguracion.AsNoTracking().SingleAsync(ct);
        var p = await db.PaletasTema.AsNoTracking().SingleAsync(x => x.Id == tema.PaletaId, ct);
        return new TemaResponse(
            new PaletaResponse(p.Id, p.Clave, p.Nombre, p.ColorMarca, p.ColorAcento, p.EsPredefinida),
            tema.ColorMarca ?? p.ColorMarca,
            tema.ColorAcento ?? p.ColorAcento,
            tema.ColorMarca is not null || tema.ColorAcento is not null,
            tema.LogoClave,
            tema.LogoAlt,
            Modificado(tema));
    }

    private static async Task<StoreSettingsResponse> TiendaAsync(SitioDbContext db, CancellationToken ct)
    {
        var s = await db.StoreSettings.AsNoTracking().SingleAsync(ct);
        var metodos = await db.MetodosPago.AsNoTracking().OrderBy(m => m.Orden).ToListAsync(ct);
        return new StoreSettingsResponse(
            s.TiendaAbierta,
            s.MensajeCerrada,
            s.SpeiClabe is null ? null : new DatosSpei(s.SpeiBanco, s.SpeiTitular, s.SpeiClabe),
            s.WhatsappPedidos,
            s.UmbralPocasExistencias,
            s.LimitePedidosPorIp,
            [.. metodos.Select(m => new MetodoPagoDto(MetodosPago.Clave(m.Clave), m.Nombre, m.Activo, m.VencimientoMinutos))],
            Modificado(s));
    }
}
