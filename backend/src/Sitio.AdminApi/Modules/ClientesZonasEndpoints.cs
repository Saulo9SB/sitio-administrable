using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Common;
using Sitio.Application.Configuracion;
using Sitio.Domain.Clientes;
using Sitio.Domain.Common;
using Sitio.Domain.Tienda;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

public sealed record TipoVentaResponse(Guid Id, string Clave, string Nombre, bool EsCredito, int DiasCredito, string MetodoPagoSat,
    string? FormaPagoSat, bool Activo, bool PorOmision);

public sealed record EditarTipoVenta(string? Nombre, bool Activo);

public sealed record ClienteResumen(Guid Id, string Telefono, string Nombre, bool EsGenerico, string? Rfc, string? RazonSocial,
    string TipoVentaClave, string TipoVentaNombre, bool Activo, bool DatosPorRevisar, DateTime UpdatedAt);

public sealed record CpZona(string Cp, string? Colonia);

public sealed record GuardarZona(Guid? SucursalId, string? Nombre, decimal? Costo, decimal? MinimoCompra, bool Activa, IReadOnlyList<CpZona>? Cps);

public sealed record ZonaResponse(Guid Id, Guid SucursalId, string Nombre, decimal Costo, decimal MinimoCompra, bool Activa,
    IReadOnlyList<CpZona> Cps, DateTime UpdatedAt, string UpdatedBy);

/// <summary>
/// API-066 tipos de venta, API-060 lista de clientes y API-049 zonas de entrega por sucursal.
/// </summary>
public static class ClientesZonasEndpoints
{
    /// <summary>Feature flag: habilitar ventas a crédito (doc 05 §5). En v1 está apagado.</summary>
    public const string CreditoHabilitado = "Ventas:CreditoHabilitado";

    public static RouteGroupBuilder MapClientesZonas(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        MapTiposVenta(admin.MapGroup("/sale-types").WithTags("clientes"));
        MapClientes(admin.MapGroup("/customers").WithTags("clientes"));
        MapZonas(admin.MapGroup("/delivery-zones").WithTags("zonas"));
        return admin;
    }

    private static Microsoft.AspNetCore.Http.HttpResults.ValidationProblem Invalido(string campo, string mensaje) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensaje] }, title: "Hay datos por corregir.");

    // ---------------- API-066: tipos de venta ----------------

    private static TipoVentaResponse Respuesta(TipoVenta t) =>
        new(t.Id, t.Clave, t.Nombre, t.EsCredito, t.DiasCredito, t.MetodoPagoSat, t.FormaPagoSat, t.Activo, t.Clave == TipoVenta.Contado);

    private static void MapTiposVenta(RouteGroupBuilder tipos)
    {
        tipos.MapGet("/", async (SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok((await db.TiposVenta.AsNoTracking().OrderBy(t => t.EsCredito).ThenBy(t => t.Clave).ToListAsync(ct)).Select(Respuesta)));

        tipos.MapPut("/{id:guid}", async Task<IResult> (Guid id, EditarTipoVenta cmd, SitioDbContext db, IConfiguration config, CancellationToken ct) =>
        {
            var tipo = await db.TiposVenta.SingleOrDefaultAsync(t => t.Id == id, ct);
            if (tipo is null)
            {
                return ApiResults.NoEncontrado("El tipo de venta no existe.");
            }

            var nombre = Normalizar.Texto(cmd.Nombre);
            if (nombre is null || nombre.Length > TipoVenta.NombreMaxLength)
            {
                return Invalido("nombre", $"Escribe el nombre (hasta {TipoVenta.NombreMaxLength} caracteres).");
            }

            if (cmd.Activo && !tipo.Activo && tipo.EsCredito && !config.GetValue<bool>(CreditoHabilitado))
            {
                throw new BusinessRuleException("credito_no_habilitado",
                    "Las ventas a crédito todavía no están habilitadas: faltan el límite, el saldo y los complementos de pago.");
            }

            if (!cmd.Activo && tipo.Clave == TipoVenta.Contado)
            {
                throw new BusinessRuleException("tipo_venta_por_omision", "Contado es el tipo de venta por omisión y no se puede desactivar.");
            }

            tipo.Editar(nombre);
            tipo.CambiarEstado(cmd.Activo);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(tipo));
        });
    }

    // ---------------- API-060: clientes ----------------

    private static void MapClientes(RouteGroupBuilder clientes)
    {
        clientes.MapGet("/", async Task<IResult> (string? q, bool? generico, string? tipoVenta, string? estatus, int? pagina, int? tamano,
            SitioDbContext db, CancellationToken ct) =>
        {
            bool? activo = estatus?.Trim().ToLowerInvariant() switch
            {
                null or "" => null,
                "activo" => true,
                "inactivo" => false,
                _ => default(bool?),
            };
            if (activo is null && !string.IsNullOrWhiteSpace(estatus))
            {
                return Invalido("estatus", "El estatus es activo o inactivo.");
            }

            var consulta =
                from c in db.Clientes.AsNoTracking()
                join t in db.TiposVenta.AsNoTracking() on c.TipoVentaId equals t.Id
                select new { c, t };
            if (generico is not null)
            {
                consulta = consulta.Where(x => x.c.EsGenerico == generico);
            }

            if (activo is not null)
            {
                consulta = consulta.Where(x => x.c.Activo == activo);
            }

            if (Normalizar.Texto(tipoVenta)?.ToUpperInvariant() is { } clave)
            {
                consulta = consulta.Where(x => x.t.Clave == clave);
            }

            if (Normalizar.Texto(q) is { } termino)
            {
                // Teléfono por dígitos (acepta "477 123-45"), nombre y razón social sin acentos, RFC en mayúsculas.
                var digitos = new string([.. termino.Where(char.IsAsciiDigit)]);
                var rfc = termino.ToUpperInvariant();
                consulta = consulta.Where(x =>
                    (digitos.Length >= 3 && x.c.Telefono.Contains(digitos))
                    || SitioDbContext.NormalizarNombre(x.c.Nombre).Contains(SitioDbContext.NormalizarNombre(termino))
                    || (x.c.RazonSocial != null && SitioDbContext.NormalizarNombre(x.c.RazonSocial).Contains(SitioDbContext.NormalizarNombre(termino)))
                    || (x.c.Rfc != null && x.c.Rfc.StartsWith(rfc)));
            }

            var (numero, size) = Paginacion.Normalizar(pagina, tamano);
            var total = await consulta.CountAsync(ct);
            var items = await consulta.OrderBy(x => x.c.Nombre).ThenBy(x => x.c.Id)
                .Skip((numero - 1) * size).Take(size)
                .Select(x => new ClienteResumen(x.c.Id, x.c.Telefono, x.c.Nombre, x.c.EsGenerico, x.c.Rfc, x.c.RazonSocial,
                    x.t.Clave, x.t.Nombre, x.c.Activo, x.c.DatosPorRevisar, x.c.UpdatedAt))
                .ToListAsync(ct);
            return TypedResults.Ok(new Pagina<ClienteResumen>(items, total, numero, size));
        });
    }

    // ---------------- API-049: zonas de entrega ----------------

    private static async Task<ZonaResponse> ZonaAsync(SitioDbContext db, ZonaEntrega z, CancellationToken ct) =>
        new(z.Id, z.SucursalId, z.Nombre, z.Costo, z.MinimoCompra, z.Activa,
            await db.ZonasEntregaCp.AsNoTracking().Where(c => c.ZonaId == z.Id).OrderBy(c => c.Cp).ThenBy(c => c.Colonia)
                .Select(c => new CpZona(c.Cp, c.Colonia)).ToListAsync(ct),
            z.UpdatedAt, z.UpdatedBy);

    /// <summary>
    /// Sucursal con la que trabaja la petición: la del usuario (SEC-009) o, para el Administrador, la
    /// que indique. La sucursal debe ser visible para el usuario.
    /// </summary>
    private static async Task<(Guid? Sucursal, IResult? Error)> SucursalAsync(Guid? pedida, IFiltroSucursal filtro, SitioDbContext db, CancellationToken ct)
    {
        var sucursal = filtro.SucursalId ?? pedida;
        if (sucursal is null)
        {
            return (null, Invalido("sucursalId", "Elige la sucursal."));
        }

        if (filtro.SucursalId is { } propia && pedida is { } otra && otra != propia)
        {
            return (null, TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Sin acceso a esa sucursal."));
        }

        return await db.Sucursales.AnyAsync(s => s.Id == sucursal, ct)
            ? (sucursal, null)
            : (null, ApiResults.NoEncontrado("La sucursal no existe."));
    }

    private static async Task<IResult?> ValidarZonaAsync(GuardarZona cmd, SitioDbContext db, CancellationToken ct)
    {
        var nombre = Normalizar.Texto(cmd.Nombre);
        if (nombre is null || nombre.Length > ZonaEntrega.NombreMaxLength)
        {
            return Invalido("nombre", $"Escribe el nombre (hasta {ZonaEntrega.NombreMaxLength} caracteres).");
        }

        if (cmd.Costo is not >= 0)
        {
            return Invalido("costo", "El costo de envío no puede ser negativo (0 = gratis).");
        }

        if (cmd.MinimoCompra is not >= 0)
        {
            return Invalido("minimoCompra", "La compra mínima no puede ser negativa.");
        }

        var cps = cmd.Cps ?? [];
        if (cps.Count == 0)
        {
            return Invalido("cps", "Agrega al menos un código postal.");
        }

        foreach (var c in cps)
        {
            var colonia = Normalizar.Texto(c.Colonia);
            var existe = c.Cp is { Length: 5 } && await db.CodigosPostales.AnyAsync(
                x => x.Cp == c.Cp && (colonia == null || x.Asentamiento == colonia), ct);
            if (!existe)
            {
                return Invalido("cps", colonia is null
                    ? $"El código postal {c.Cp} no está en el catálogo."
                    : $"La colonia {colonia} no está en el código postal {c.Cp}.");
            }
        }

        return null;
    }

    private static async Task GuardarCpsAsync(SitioDbContext db, Guid zona, IReadOnlyList<CpZona> cps, CancellationToken ct)
    {
        await db.ZonasEntregaCp.Where(c => c.ZonaId == zona).ExecuteDeleteAsync(ct);
        db.ZonasEntregaCp.AddRange(cps.Select(c => new ZonaEntregaCp(zona, c.Cp, Normalizar.Texto(c.Colonia))));
    }

    private static void MapZonas(RouteGroupBuilder zonas)
    {
        zonas.MapGet("/", async Task<IResult> (Guid? sucursal, IFiltroSucursal filtro, SitioDbContext db, CancellationToken ct) =>
        {
            var propia = filtro.SucursalId ?? sucursal;
            var lista = await db.ZonasEntrega.AsNoTracking()
                .Where(z => propia == null || z.SucursalId == propia)
                .Where(z => db.Sucursales.Any(s => s.Id == z.SucursalId))
                .OrderBy(z => z.Nombre).ToListAsync(ct);
            var respuesta = new List<ZonaResponse>(lista.Count);
            foreach (var z in lista)
            {
                respuesta.Add(await ZonaAsync(db, z, ct));
            }

            return TypedResults.Ok(respuesta);
        });

        zonas.MapPost("/", async Task<IResult> (GuardarZona cmd, IFiltroSucursal filtro, SitioDbContext db, CancellationToken ct) =>
        {
            var (sucursal, error) = await SucursalAsync(cmd.SucursalId, filtro, db, ct);
            if (error is not null)
            {
                return error;
            }

            if (await ValidarZonaAsync(cmd, db, ct) is { } invalido)
            {
                return invalido;
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var zona = new ZonaEntrega(sucursal!.Value, Normalizar.Texto(cmd.Nombre)!, cmd.Costo!.Value, cmd.MinimoCompra!.Value);
            zona.CambiarEstado(cmd.Activa);
            db.ZonasEntrega.Add(zona);
            await db.SaveChangesAsync(ct);
            await GuardarCpsAsync(db, zona.Id, cmd.Cps!, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return TypedResults.Created($"/api/admin/delivery-zones/{zona.Id}", await ZonaAsync(db, zona, ct));
        });

        zonas.MapPut("/{id:guid}", async Task<IResult> (Guid id, GuardarZona cmd, IFiltroSucursal filtro, SitioDbContext db, CancellationToken ct) =>
        {
            var zona = await db.ZonasEntrega.SingleOrDefaultAsync(z => z.Id == id, ct);
            // Una zona de otra sucursal se trata como inexistente (no se revela que existe).
            if (zona is null || (filtro.SucursalId is { } propia && zona.SucursalId != propia))
            {
                return ApiResults.NoEncontrado("La zona no existe.");
            }

            if (await ValidarZonaAsync(cmd, db, ct) is { } invalido)
            {
                return invalido;
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            zona.Editar(Normalizar.Texto(cmd.Nombre)!, cmd.Costo!.Value, cmd.MinimoCompra!.Value);
            zona.CambiarEstado(cmd.Activa);
            await GuardarCpsAsync(db, zona.Id, cmd.Cps!, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return TypedResults.Ok(await ZonaAsync(db, zona, ct));
        });
    }
}
