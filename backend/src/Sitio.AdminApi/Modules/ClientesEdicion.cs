using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Common;
using Sitio.Application.Contenido;
using Sitio.Application.Empresas;
using Sitio.Domain.Clientes;
using Sitio.Domain.Empresas;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

public sealed record GuardarCliente(
    string? Telefono, string? Nombre, bool EsGenerico, Guid? TipoVentaId,
    string? TipoPersona, string? Rfc, string? RazonSocial, Guid? RegimenCapitalId, string? RegimenFiscal, string? UsoCfdi,
    string? Calle, string? NoExterior, string? NoInterior, string? Colonia, string? Ciudad, string? Estado, string? CodigoPostal, string? Pais,
    bool Activo = true);

public sealed record ContactoResponse(Guid Id, string Nombre, string? Telefono, string? Correo, bool RecibeFacturas, bool EsPrincipal,
    string Estado, bool Activo);

public sealed record ClienteDetalle(
    Guid Id, string Telefono, string Nombre, bool EsGenerico, Guid TipoVentaId,
    string? TipoPersona, string? Rfc, string? RazonSocial, Guid? RegimenCapitalId, string? RegimenFiscal, string? UsoCfdi,
    string? Calle, string? NoExterior, string? NoInterior, string? Colonia, string? Ciudad, string? Estado, string? CodigoPostal, string Pais,
    bool Activo, bool DatosPorRevisar, IReadOnlyList<ContactoResponse> Contactos, Modificacion Modificado);

/// <summary>
/// API-061: alta y edición de clientes (doc 05 §2-4). El genérico lleva los datos fiscales fijos y
/// el CP de la empresa; el que factura, datos fiscales y domicilio completos y compatibles con el
/// SAT. El teléfono (10 dígitos, sin +52) genera o actualiza el contacto principal.
/// </summary>
public static partial class ClientesEdicion
{
    [GeneratedRegex(Empresa.RfcPattern)]
    private static partial Regex RfcValido();

    /// <summary>Quita espacios, guiones, paréntesis y la lada +52; deben quedar 10 dígitos.</summary>
    public static string? NormalizarTelefono(string? valor)
    {
        var d = Normalizar.Digitos(valor);
        if (d is { Length: 12 } && d.StartsWith("52", StringComparison.Ordinal))
        {
            d = d[2..];
        }

        return d is { Length: Cliente.TelefonoLength } ? d : null;
    }

    public static RouteGroupBuilder MapClientesEdicion(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        var clientes = admin.MapGroup("/customers").WithTags("clientes");

        clientes.MapGet("/{id:guid}", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
            await db.Clientes.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct) is { } c
                ? TypedResults.Ok(await DetalleAsync(db, c, ct))
                : ApiResults.NoEncontrado("El cliente no existe."));

        clientes.MapPost("/", async Task<IResult> (GuardarCliente cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var (datos, errores) = await ValidarAsync(cmd, db, ct);
            if (errores.Count > 0)
            {
                return TypedResults.ValidationProblem(errores, title: "Hay datos por corregir.");
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var cliente = new Cliente(datos.Telefono, datos.Nombre, datos.TipoVentaId);
            Aplicar(cliente, cmd, datos);
            db.Clientes.Add(cliente);
            await db.SaveChangesAsync(ct);
            db.ClientesContactos.Add(new ClienteContacto(cliente.Id, datos.Nombre, datos.Telefono, null, false, true, EstadoContacto.Aprobado));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return TypedResults.Created($"/api/admin/customers/{cliente.Id}", await DetalleAsync(db, cliente, ct));
        });

        clientes.MapPut("/{id:guid}", async Task<IResult> (Guid id, GuardarCliente cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var cliente = await db.Clientes.SingleOrDefaultAsync(c => c.Id == id, ct);
            if (cliente is null)
            {
                return ApiResults.NoEncontrado("El cliente no existe.");
            }

            var (datos, errores) = await ValidarAsync(cmd, db, ct, cliente.TipoVentaId);
            if (errores.Count > 0)
            {
                return TypedResults.ValidationProblem(errores, title: "Hay datos por corregir.");
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            cliente.Editar(datos.Telefono, datos.Nombre, datos.TipoVentaId);
            Aplicar(cliente, cmd, datos);
            cliente.CambiarEstado(cmd.Activo);
            cliente.MarcarRevisado();
            var principal = await db.ClientesContactos.SingleOrDefaultAsync(k => k.ClienteId == id && k.EsPrincipal, ct);
            if (principal is null)
            {
                db.ClientesContactos.Add(new ClienteContacto(id, datos.Nombre, datos.Telefono, null, false, true, EstadoContacto.Aprobado));
            }
            else
            {
                principal.CambiarTelefono(datos.Telefono);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return TypedResults.Ok(await DetalleAsync(db, cliente, ct));
        });

        return admin;
    }

    private sealed record Datos(string Telefono, string Nombre, Guid TipoVentaId, TipoPersona? TipoPersona, string? Rfc, string? RazonSocial,
        string? CodigoPostal, string CpGenerico);

    private static async Task<(Datos Datos, Dictionary<string, string[]> Errores)> ValidarAsync(GuardarCliente cmd, SitioDbContext db,
        CancellationToken ct, Guid? tipoActual = null)
    {
        var errores = new Dictionary<string, string[]>();
        void Error(string campo, string mensaje) => errores[campo] = [mensaje];

        var telefono = NormalizarTelefono(cmd.Telefono);
        if (telefono is null)
        {
            Error("telefono", "El teléfono debe tener 10 dígitos (sin +52).");
        }

        var nombre = Normalizar.Texto(cmd.Nombre);
        if (nombre is null || nombre.Length > Cliente.NombreMaxLength)
        {
            Error("nombre", $"Escribe el nombre (hasta {Cliente.NombreMaxLength} caracteres).");
        }

        var tipoVenta = cmd.TipoVentaId is { } t
            ? await db.TiposVenta.AsNoTracking().SingleOrDefaultAsync(x => x.Id == t, ct)
            : await db.TiposVenta.AsNoTracking().SingleOrDefaultAsync(x => x.Clave == TipoVenta.Contado, ct);
        // Un tipo inactivo no se asigna; si el cliente ya lo tenía, se conserva.
        if (tipoVenta is null || (!tipoVenta.Activo && tipoVenta.Id != tipoActual))
        {
            Error("tipoVentaId", "Elige un tipo de venta activo.");
        }

        var cpEmpresa = await db.Empresas.AsNoTracking().OrderBy(e => e.CreatedAt).Select(e => e.CodigoPostalFiscal).FirstOrDefaultAsync(ct) ?? "00000";
        TipoPersona? tipo = null;
        string? rfc = null, razon = null, cp = null;
        if (!cmd.EsGenerico)
        {
            tipo = TiposPersona.Parse(cmd.TipoPersona);
            if (tipo is null)
            {
                Error("tipoPersona", "Elige persona física o moral.");
            }

            rfc = Normalizar.Mayusculas(cmd.Rfc);
            if (rfc is null || !RfcValido().IsMatch(rfc) || rfc == Cliente.RfcGenerico
                || (tipo == TipoPersona.Moral && rfc.Length != Empresa.RfcMoralLength)
                || (tipo == TipoPersona.Fisica && rfc.Length != Empresa.RfcFisicaLength))
            {
                Error("rfc", "El RFC no es válido: 12 caracteres para persona moral, 13 para física (y no el genérico).");
            }

            razon = Normalizar.Mayusculas(cmd.RazonSocial);
            if (razon is null || razon.Length > Cliente.RazonSocialMaxLength)
            {
                Error("razonSocial", "Escribe la razón social como en la constancia, sin régimen capital.");
            }

            if (tipo == TipoPersona.Fisica && cmd.RegimenCapitalId is not null)
            {
                Error("regimenCapitalId", "El régimen capital solo aplica a personas morales.");
            }

            if (tipo is { } tp)
            {
                var regimen = Normalizar.Texto(cmd.RegimenFiscal);
                var uso = Normalizar.Mayusculas(cmd.UsoCfdi);
                if (!await db.RegimenesFiscales.AnyAsync(r => r.Clave == regimen && (tp == TipoPersona.Moral ? r.AplicaMoral : r.AplicaFisica), ct))
                {
                    Error("regimenFiscal", "El régimen fiscal no aplica a ese tipo de persona.");
                }
                else if (!await db.UsosCfdi.AnyAsync(u => u.Clave == uso && (tp == TipoPersona.Moral ? u.AplicaMoral : u.AplicaFisica), ct)
                    || !await db.RegimenesFiscalesUsosCfdi.AnyAsync(x => x.RegimenFiscalClave == regimen && x.UsoCfdiClave == uso, ct))
                {
                    Error("usoCfdi", "El uso CFDI no es compatible con el régimen fiscal.");
                }
            }

            cp = Normalizar.Digitos(cmd.CodigoPostal);
            if (cp is not { Length: 5 } || !await db.CodigosPostales.AnyAsync(c => c.Cp == cp, ct))
            {
                Error("codigoPostal", "El código postal no está en el catálogo.");
            }

            foreach (var (campo, valor, maximo) in new[]
            {
                ("calle", cmd.Calle, Cliente.CalleMaxLength), ("noExterior", cmd.NoExterior, Cliente.NumeroMaxLength),
                ("colonia", cmd.Colonia, Cliente.ColoniaMaxLength), ("ciudad", cmd.Ciudad, Cliente.CiudadMaxLength),
                ("estado", cmd.Estado, Cliente.EstadoMaxLength),
            })
            {
                if (Normalizar.Texto(valor) is not { } v || v.Length > maximo)
                {
                    Error(campo, "Este dato del domicilio fiscal es obligatorio para facturar.");
                }
            }
        }

        if (Normalizar.Mayusculas(cmd.Pais) is { } pais && (pais.Length != 3 || !pais.All(char.IsAsciiLetterUpper)))
        {
            Error("pais", "El país es una clave de 3 letras (MEX).");
        }

        return (new Datos(telefono ?? "", nombre ?? "", tipoVenta?.Id ?? Guid.Empty, tipo, rfc, razon, cp, cpEmpresa), errores);
    }

    private static void Aplicar(Cliente cliente, GuardarCliente cmd, Datos d)
    {
        if (cmd.EsGenerico)
        {
            cliente.HacerGenerico(d.CpGenerico);
        }
        else
        {
            cliente.FijarDatosFiscales(d.TipoPersona!.Value, d.Rfc!, d.RazonSocial!, cmd.RegimenCapitalId,
                Normalizar.Texto(cmd.RegimenFiscal)!, Normalizar.Mayusculas(cmd.UsoCfdi)!, d.CodigoPostal!);
        }

        cliente.FijarDomicilio(Normalizar.Texto(cmd.Calle), Normalizar.Texto(cmd.NoExterior), Normalizar.Texto(cmd.NoInterior),
            Normalizar.Texto(cmd.Colonia), Normalizar.Texto(cmd.Ciudad), Normalizar.Texto(cmd.Estado), Normalizar.Mayusculas(cmd.Pais) ?? "MEX");
    }

    private static async Task<ClienteDetalle> DetalleAsync(SitioDbContext db, Cliente c, CancellationToken ct)
    {
        var contactos = await db.ClientesContactos.AsNoTracking().Where(k => k.ClienteId == c.Id)
            .OrderByDescending(k => k.EsPrincipal).ThenBy(k => k.Nombre).ToListAsync(ct);
        return new ClienteDetalle(c.Id, c.Telefono, c.Nombre, c.EsGenerico, c.TipoVentaId,
            c.TipoPersona is { } tp ? TiposPersona.Texto(tp) : null, c.Rfc, c.RazonSocial, c.RegimenCapitalId, c.RegimenFiscal, c.UsoCfdi,
            c.Calle, c.NoExterior, c.NoInterior, c.Colonia, c.Ciudad, c.Estado, c.CodigoPostal, c.Pais, c.Activo, c.DatosPorRevisar,
            [.. contactos.Select(k => new ContactoResponse(k.Id, k.Nombre, k.Telefono, k.Correo, k.RecibeFacturas, k.EsPrincipal,
                k.Estado.ToString().ToLowerInvariant(), k.Activo))],
            new Modificacion(c.UpdatedAt, c.UpdatedBy));
    }
}
