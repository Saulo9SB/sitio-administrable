using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Common;
using Sitio.Application.Empresas;
using Sitio.Domain.Common;
using Sitio.Domain.Empresas;
using Sitio.Infrastructure.Persistence;
using static Sitio.AdminApi.Modules.ContenidoEndpoints;

namespace Sitio.AdminApi.Modules;

/// <summary>API-009 (empresa) y API-012 (sucursales con su A01). Rutas del doc 04 §8.</summary>
public static class EmpresasEndpoints
{
    public static RouteGroupBuilder MapEmpresas(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        var empresas = admin.MapGroup("/empresas").WithTags("empresas");
        var sucursales = admin.MapGroup("/sucursales").WithTags("sucursales");

        empresas.MapGet("/", async (SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok((await db.Empresas.AsNoTracking().OrderBy(e => e.Abreviatura).ToListAsync(ct)).Select(Respuesta)));

        empresas.MapGet("/{id:guid}", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
            await db.Empresas.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, ct) is { } empresa
                ? TypedResults.Ok(Respuesta(empresa))
                : ApiResults.NoEncontrado("La empresa no existe."));

        empresas.MapPost("/", async Task<IResult> (GuardarEmpresa cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var datos = Datos(cmd);
            if (await ValidarSatAsync(db, datos, ct) is { } errores)
            {
                return errores;
            }

            var empresa = new Empresa(datos.Abreviatura, datos.RazonSocial, datos.Tipo, datos.Rfc, datos.Regimen, datos.Uso, datos.CodigoPostal);
            empresa.Editar(datos.Abreviatura, datos.RazonSocial, datos.NombreComercial, datos.Tipo, datos.Rfc, datos.Regimen, cmd.RegimenCapitalId, datos.Uso, datos.CodigoPostal);
            db.Empresas.Add(empresa);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"{AdminEndpoints.Prefix}/empresas/{empresa.Id}", Respuesta(empresa));
        }).WithValidation<GuardarEmpresa>();

        empresas.MapPut("/{id:guid}", async Task<IResult> (Guid id, GuardarEmpresa cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Empresas.SingleOrDefaultAsync(e => e.Id == id, ct) is not { } empresa)
            {
                return ApiResults.NoEncontrado("La empresa no existe.");
            }

            var datos = Datos(cmd);
            if (await ValidarSatAsync(db, datos, ct) is { } errores)
            {
                return errores;
            }

            empresa.Editar(datos.Abreviatura, datos.RazonSocial, datos.NombreComercial, datos.Tipo, datos.Rfc, datos.Regimen, cmd.RegimenCapitalId, datos.Uso, datos.CodigoPostal);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(empresa));
        }).WithValidation<GuardarEmpresa>();

        // API-010: una empresa con sucursales activas no se desactiva; el 409 las lista.
        empresas.MapPost("/{id:guid}/desactivar", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Empresas.SingleOrDefaultAsync(e => e.Id == id, ct) is not { } empresa)
            {
                return ApiResults.NoEncontrado("La empresa no existe.");
            }

            var activas = await db.Sucursales.AsNoTracking().Where(s => s.EmpresaId == id && s.Activa)
                .OrderBy(s => s.Nombre).Select(s => new { s.Id, s.Abreviatura, s.Nombre }).ToListAsync(ct);
            if (activas.Count > 0)
            {
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "La operación no se puede completar.",
                    detail: "Desactiva primero sus sucursales activas.",
                    extensions: new Dictionary<string, object?> { ["code"] = "empresa_con_sucursales_activas", ["sucursales"] = activas });
            }

            empresa.CambiarEstado(false);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(empresa));
        });

        empresas.MapPost("/{id:guid}/activar", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Empresas.SingleOrDefaultAsync(e => e.Id == id, ct) is not { } empresa)
            {
                return ApiResults.NoEncontrado("La empresa no existe.");
            }

            empresa.CambiarEstado(true);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(empresa));
        });

        empresas.MapGet("/{id:guid}/sucursales", async (Guid id, bool? activa, SitioDbContext db, CancellationToken ct) =>
        {
            var lista = await db.Sucursales.AsNoTracking()
                .Where(s => s.EmpresaId == id && (activa == null || s.Activa == activa))
                .OrderBy(s => s.Nombre).ToListAsync(ct);
            var almacenes = await AlmacenesAsync(db, lista.Select(s => s.Id), ct);
            return TypedResults.Ok(lista.Select(s => Respuesta(s, almacenes)));
        });

        // API-012: la sucursal nace con su A01 (lo crea la BD) y solo en una empresa activa.
        empresas.MapPost("/{id:guid}/sucursales", async Task<IResult> (Guid id, GuardarSucursal cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Empresas.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, ct) is not { } empresa)
            {
                return ApiResults.NoEncontrado("La empresa no existe.");
            }

            if (!empresa.Activa)
            {
                throw new BusinessRuleException("empresa_inactiva", "No se crean sucursales en una empresa inactiva.");
            }

            var sucursal = new Sucursal(id, Normalizar.Mayusculas(cmd.Abreviatura)!, Normalizar.Texto(cmd.Nombre)!);
            Editar(sucursal, cmd);
            db.Sucursales.Add(sucursal);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"{AdminEndpoints.Prefix}/sucursales/{sucursal.Id}",
                Respuesta(sucursal, await AlmacenesAsync(db, [sucursal.Id], ct)));
        }).WithValidation<GuardarSucursal>();

        sucursales.MapGet("/{id:guid}", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
            await db.Sucursales.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct) is { } sucursal
                ? TypedResults.Ok(Respuesta(sucursal, await AlmacenesAsync(db, [id], ct)))
                : ApiResults.NoEncontrado("La sucursal no existe."));

        sucursales.MapPut("/{id:guid}", async Task<IResult> (Guid id, GuardarSucursal cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Sucursales.SingleOrDefaultAsync(s => s.Id == id, ct) is not { } sucursal)
            {
                return ApiResults.NoEncontrado("La sucursal no existe.");
            }

            Editar(sucursal, cmd);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(sucursal, await AlmacenesAsync(db, [id], ct)));
        }).WithValidation<GuardarSucursal>();

        sucursales.MapGet("/{id:guid}/almacenes", async (Guid id, SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok((await AlmacenesAsync(db, [id], ct)).GetValueOrDefault(id, [])));

        // API-014: almacenes adicionales (A02, A03…). El A01 lo crea la BD con la sucursal.
        sucursales.MapPost("/{id:guid}/almacenes", async Task<IResult> (Guid id, GuardarAlmacen cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Sucursales.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct) is not { } sucursal)
            {
                return ApiResults.NoEncontrado("La sucursal no existe.");
            }

            if (!sucursal.Activa)
            {
                throw new BusinessRuleException("sucursal_inactiva", "No se agregan almacenes a una sucursal inactiva.");
            }

            var almacen = new Almacen(id, Normalizar.Mayusculas(cmd.Codigo)!, Normalizar.Texto(cmd.Nombre)!);
            db.Almacenes.Add(almacen);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"{AdminEndpoints.Prefix}/almacenes/{almacen.Id}", Almacen(almacen));
        }).WithValidation<GuardarAlmacen>();

        var almacenes = admin.MapGroup("/almacenes").WithTags("sucursales");

        // Solo se renombra: el código y la sucursal no cambian (DB-015).
        almacenes.MapPut("/{id:guid}", async Task<IResult> (Guid id, RenombrarAlmacen cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Almacenes.SingleOrDefaultAsync(a => a.Id == id, ct) is not { } almacen)
            {
                return ApiResults.NoEncontrado("El almacén no existe.");
            }

            almacen.Renombrar(Normalizar.Texto(cmd.Nombre)!);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Almacen(almacen));
        }).WithValidation<RenombrarAlmacen>();

        almacenes.MapPost("/{id:guid}/desactivar", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Almacenes.SingleOrDefaultAsync(a => a.Id == id, ct) is not { } almacen)
            {
                return ApiResults.NoEncontrado("El almacén no existe.");
            }

            if (almacen.EsPrincipal && await db.Sucursales.AnyAsync(s => s.Id == almacen.SucursalId && s.Activa, ct))
            {
                throw new BusinessRuleException("almacen_principal", "El almacén principal no se desactiva mientras la sucursal esté activa.");
            }

            if (await db.Existencias.AnyAsync(e => e.AlmacenId == id && (e.Stock > 0 || e.Reservado > 0), ct))
            {
                throw new BusinessRuleException("almacen_con_existencias", "El almacén tiene existencias o apartados; muévelos antes de desactivarlo.");
            }

            almacen.CambiarEstado(false);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Almacen(almacen));
        });

        almacenes.MapPost("/{id:guid}/activar", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Almacenes.SingleOrDefaultAsync(a => a.Id == id, ct) is not { } almacen)
            {
                return ApiResults.NoEncontrado("El almacén no existe.");
            }

            almacen.CambiarEstado(true);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Almacen(almacen));
        });

        return admin;
    }

    private sealed record DatosEmpresa(
        string Abreviatura, string RazonSocial, string? NombreComercial, TipoPersona Tipo, string Rfc,
        string Regimen, Guid? RegimenCapitalId, string Uso, string CodigoPostal);

    private static DatosEmpresa Datos(GuardarEmpresa cmd) => new(
        Normalizar.Mayusculas(cmd.Abreviatura)!, Normalizar.Mayusculas(cmd.RazonSocial)!, Normalizar.Texto(cmd.NombreComercial),
        TiposPersona.Parse(cmd.TipoPersona)!.Value, Normalizar.Mayusculas(cmd.Rfc)!, Normalizar.Texto(cmd.RegimenFiscal)!,
        cmd.RegimenCapitalId, Normalizar.Mayusculas(cmd.UsoCfdi)!, Normalizar.Digitos(cmd.CodigoPostalFiscal)!);

    /// <summary>
    /// Compatibilidad con los catálogos SAT (la BD la vuelve a revisar con un trigger): devuelve un
    /// 400 con el campo que falla, o null si todo cuadra.
    /// </summary>
    private static async Task<IResult?> ValidarSatAsync(SitioDbContext db, DatosEmpresa d, CancellationToken ct)
    {
        var errores = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var moral = d.Tipo == TipoPersona.Moral;
        var persona = moral ? "moral" : "física";

        var regimen = await db.RegimenesFiscales.AsNoTracking().SingleOrDefaultAsync(r => r.Clave == d.Regimen, ct);
        if (regimen is null)
        {
            errores["regimenFiscal"] = ["El régimen fiscal no existe en el catálogo del SAT."];
        }
        else if (!(moral ? regimen.AplicaMoral : regimen.AplicaFisica))
        {
            errores["regimenFiscal"] = [$"El régimen {d.Regimen} no aplica a persona {persona}."];
        }

        var uso = await db.UsosCfdi.AsNoTracking().SingleOrDefaultAsync(u => u.Clave == d.Uso, ct);
        if (uso is null)
        {
            errores["usoCfdi"] = ["El uso CFDI no existe en el catálogo del SAT."];
        }
        else if (!(moral ? uso.AplicaMoral : uso.AplicaFisica))
        {
            errores["usoCfdi"] = [$"El uso {d.Uso} no aplica a persona {persona}."];
        }
        else if (regimen is not null && !await db.RegimenesFiscalesUsosCfdi.AnyAsync(x => x.RegimenFiscalClave == d.Regimen && x.UsoCfdiClave == d.Uso, ct))
        {
            errores["usoCfdi"] = [$"El uso {d.Uso} no es compatible con el régimen {d.Regimen}."];
        }

        if (moral && d.RegimenCapitalId is { } capital && !await db.RegimenesCapital.AnyAsync(r => r.Id == capital && r.Activo, ct))
        {
            errores["regimenCapitalId"] = ["El régimen capital no existe o está inactivo."];
        }

        return errores.Count == 0 ? null : TypedResults.ValidationProblem(errores, title: "Hay datos por corregir.");
    }

    private static void Editar(Sucursal sucursal, GuardarSucursal cmd) => sucursal.Editar(
        Normalizar.Mayusculas(cmd.Abreviatura)!, Normalizar.Texto(cmd.Nombre)!, Normalizar.Texto(cmd.Direccion),
        Normalizar.Digitos(cmd.Telefono), Normalizar.Texto(cmd.Horario), Normalizar.Texto(cmd.MapaUrl),
        Normalizar.Digitos(cmd.CodigoPostal), cmd.EncargadoId);

    private static async Task<Dictionary<Guid, List<AlmacenResponse>>> AlmacenesAsync(SitioDbContext db, IEnumerable<Guid> sucursales, CancellationToken ct)
    {
        var ids = sucursales.ToList();
        return (await db.Almacenes.AsNoTracking().Where(a => ids.Contains(a.SucursalId)).OrderBy(a => a.Codigo).ToListAsync(ct))
            .GroupBy(a => a.SucursalId)
            .ToDictionary(g => g.Key, g => g.Select(a => new AlmacenResponse(a.Id, a.Codigo, a.Nombre, a.EsPrincipal, a.Activo)).ToList());
    }

    private static AlmacenResponse Almacen(Almacen a) => new(a.Id, a.Codigo, a.Nombre, a.EsPrincipal, a.Activo);

    private static EmpresaResponse Respuesta(Empresa e) => new(
        e.Id, e.Abreviatura, e.RazonSocial, e.NombreComercial, TiposPersona.Texto(e.TipoPersona), e.Rfc, e.RegimenFiscal,
        e.RegimenCapitalId, e.UsoCfdi, e.CodigoPostalFiscal, e.LogoClave, e.LogoAlt, e.Activa, Modificado(e));

    private static SucursalResponse Respuesta(Sucursal s, Dictionary<Guid, List<AlmacenResponse>> almacenes) => new(
        s.Id, s.EmpresaId, s.Abreviatura, s.Nombre, s.Direccion, s.Telefono, s.Horario, s.MapaUrl, s.CodigoPostal,
        s.EncargadoId, s.Activa, almacenes.GetValueOrDefault(s.Id, []), Modificado(s));
}
