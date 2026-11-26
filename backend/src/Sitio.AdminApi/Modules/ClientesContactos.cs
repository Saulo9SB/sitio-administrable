using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Common;
using Sitio.Domain.Clientes;
using Sitio.Domain.Common;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

public sealed record GuardarContacto(string? Nombre, string? Telefono, string? Correo, bool RecibeFacturas, bool EsPrincipal, string? Estado);

/// <summary>
/// API-062: activar, desactivar y confirmar datos fiscales de un cliente. API-063: contactos del
/// cliente (un principal, que lleva el teléfono del cliente; recibe facturas exige correo; un
/// teléfono pertenece a un solo cliente).
/// </summary>
public static partial class ClientesContactos
{
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex CorreoValido();

    public static RouteGroupBuilder MapClientesContactos(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        var clientes = admin.MapGroup("/customers").WithTags("clientes");

        // ---------------- API-062 ----------------

        clientes.MapPost("/{id:guid}/activate", (Guid id, SitioDbContext db, CancellationToken ct) => CambiarEstadoAsync(id, true, db, ct));
        clientes.MapPost("/{id:guid}/deactivate", (Guid id, SitioDbContext db, CancellationToken ct) => CambiarEstadoAsync(id, false, db, ct));

        clientes.MapPost("/{id:guid}/confirm-fiscal", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
        {
            var c = await db.Clientes.SingleOrDefaultAsync(x => x.Id == id, ct);
            if (c is null)
            {
                return ApiResults.NoEncontrado("El cliente no existe.");
            }

            var faltan = FaltantesFiscales(c);
            if (faltan.Count > 0)
            {
                throw new BusinessRuleException("datos_fiscales_incompletos",
                    $"Antes de confirmar, completa: {string.Join(", ", faltan)}.");
            }

            c.MarcarRevisado();
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(new { c.Id, c.DatosPorRevisar });
        });

        // ---------------- API-063 ----------------

        var contactos = clientes.MapGroup("/{id:guid}/contacts");

        contactos.MapGet("/", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
            await db.Clientes.AnyAsync(c => c.Id == id, ct)
                ? TypedResults.Ok(await ListaAsync(db, id, ct))
                : ApiResults.NoEncontrado("El cliente no existe."));

        contactos.MapPost("/", async Task<IResult> (Guid id, GuardarContacto cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var cliente = await db.Clientes.SingleOrDefaultAsync(c => c.Id == id, ct);
            if (cliente is null)
            {
                return ApiResults.NoEncontrado("El cliente no existe.");
            }

            var (datos, error) = await ValidarAsync(cmd, id, null, db, ct);
            if (error is not null)
            {
                return error;
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var contacto = new ClienteContacto(id, datos.Nombre, datos.Telefono, datos.Correo, cmd.RecibeFacturas, false, datos.Estado);
            db.ClientesContactos.Add(contacto);
            await db.SaveChangesAsync(ct);
            if (cmd.EsPrincipal)
            {
                await HacerPrincipalAsync(db, cliente, contacto, ct);
            }

            await tx.CommitAsync(ct);
            return TypedResults.Created($"/api/admin/customers/{id}/contacts/{contacto.Id}", await ListaAsync(db, id, ct));
        });

        contactos.MapPut("/{contacto:guid}", async Task<IResult> (Guid id, Guid contacto, GuardarContacto cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var cliente = await db.Clientes.SingleOrDefaultAsync(c => c.Id == id, ct);
            var k = await db.ClientesContactos.SingleOrDefaultAsync(x => x.Id == contacto && x.ClienteId == id, ct);
            if (cliente is null || k is null)
            {
                return ApiResults.NoEncontrado("El contacto no existe.");
            }

            if (k.EsPrincipal && !cmd.EsPrincipal)
            {
                throw new BusinessRuleException("contacto_principal",
                    "El cliente siempre tiene un contacto principal: marca otro como principal en lugar de quitarle la marca a este.");
            }

            var (datos, error) = await ValidarAsync(cmd, id, contacto, db, ct);
            if (error is not null)
            {
                return error;
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            k.Editar(datos.Nombre, datos.Telefono, datos.Correo, cmd.RecibeFacturas, datos.Estado);
            await db.SaveChangesAsync(ct);
            if (cmd.EsPrincipal)
            {
                await HacerPrincipalAsync(db, cliente, k, ct);
            }

            await tx.CommitAsync(ct);
            return TypedResults.Ok(await ListaAsync(db, id, ct));
        });

        contactos.MapDelete("/{contacto:guid}", async Task<IResult> (Guid id, Guid contacto, SitioDbContext db, CancellationToken ct) =>
        {
            var k = await db.ClientesContactos.SingleOrDefaultAsync(x => x.Id == contacto && x.ClienteId == id, ct);
            if (k is null)
            {
                return ApiResults.NoEncontrado("El contacto no existe.");
            }

            if (k.EsPrincipal)
            {
                throw new BusinessRuleException("contacto_principal", "El contacto principal no se elimina: primero marca otro como principal.");
            }

            db.ClientesContactos.Remove(k);
            await db.SaveChangesAsync(ct);
            return TypedResults.NoContent();
        });

        return admin;
    }

    private static async Task<IResult> CambiarEstadoAsync(Guid id, bool activo, SitioDbContext db, CancellationToken ct)
    {
        var c = await db.Clientes.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (c is null)
        {
            return ApiResults.NoEncontrado("El cliente no existe.");
        }

        c.CambiarEstado(activo);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new { c.Id, c.Activo });
    }

    /// <summary>Lo que falta para facturar a un cliente que no es genérico.</summary>
    public static List<string> FaltantesFiscales(Cliente c)
    {
        var faltan = new List<string>();
        if (c.EsGenerico)
        {
            return faltan;
        }

        void Si(bool falta, string nombre)
        {
            if (falta)
            {
                faltan.Add(nombre);
            }
        }

        Si(c.TipoPersona is null, "tipo de persona");
        Si(string.IsNullOrWhiteSpace(c.Rfc), "RFC");
        Si(string.IsNullOrWhiteSpace(c.RazonSocial), "razón social");
        Si(string.IsNullOrWhiteSpace(c.RegimenFiscal), "régimen fiscal");
        Si(string.IsNullOrWhiteSpace(c.UsoCfdi), "uso CFDI");
        Si(string.IsNullOrWhiteSpace(c.CodigoPostal), "código postal");
        Si(string.IsNullOrWhiteSpace(c.Calle), "calle");
        Si(string.IsNullOrWhiteSpace(c.NoExterior), "número exterior");
        Si(string.IsNullOrWhiteSpace(c.Colonia), "colonia");
        Si(string.IsNullOrWhiteSpace(c.Ciudad), "ciudad");
        Si(string.IsNullOrWhiteSpace(c.Estado), "estado");
        return faltan;
    }

    private sealed record Datos(string Nombre, string? Telefono, string? Correo, EstadoContacto Estado);

    private static async Task<(Datos Datos, IResult? Error)> ValidarAsync(GuardarContacto cmd, Guid cliente, Guid? contacto, SitioDbContext db,
        CancellationToken ct)
    {
        var errores = new Dictionary<string, string[]>();
        var nombre = Normalizar.Texto(cmd.Nombre);
        if (nombre is null || nombre.Length > ClienteContacto.NombreMaxLength)
        {
            errores["nombre"] = [$"Escribe el nombre (hasta {ClienteContacto.NombreMaxLength} caracteres)."];
        }

        var telefono = string.IsNullOrWhiteSpace(cmd.Telefono) ? null : ClientesEdicion.NormalizarTelefono(cmd.Telefono);
        if (!string.IsNullOrWhiteSpace(cmd.Telefono) && telefono is null)
        {
            errores["telefono"] = ["El teléfono debe tener 10 dígitos (sin +52)."];
        }

        var correo = Normalizar.Texto(cmd.Correo)?.ToLowerInvariant();
        if (correo is not null && (correo.Length > ClienteContacto.CorreoMaxLength || !CorreoValido().IsMatch(correo)))
        {
            errores["correo"] = ["El correo no es válido."];
        }

        if (string.IsNullOrWhiteSpace(cmd.Telefono) && correo is null)
        {
            errores["telefono"] = ["Escribe un teléfono o un correo."];
        }

        if (cmd.RecibeFacturas && correo is null)
        {
            errores["correo"] = ["Para recibir facturas, el contacto necesita correo."];
        }

        if (cmd.EsPrincipal && string.IsNullOrWhiteSpace(cmd.Telefono))
        {
            errores["telefono"] = ["El contacto principal necesita teléfono: es el teléfono del cliente."];
        }

        var estado = Normalizar.Texto(cmd.Estado)?.ToLowerInvariant() switch
        {
            null or "aprobado" => (EstadoContacto?)EstadoContacto.Aprobado,
            "pendiente" => EstadoContacto.Pendiente,
            "rechazado" => EstadoContacto.Rechazado,
            _ => null,
        };
        if (estado is null)
        {
            errores["estado"] = ["El estado es aprobado, pendiente o rechazado."];
        }

        var datos = new Datos(nombre ?? "", telefono, correo, estado ?? EstadoContacto.Aprobado);
        if (errores.Count > 0)
        {
            return (datos, TypedResults.ValidationProblem(errores, title: "Hay datos por corregir."));
        }

        // Un teléfono, un cliente (D-35): se avisa con un código claro antes de que lo rechace la BD.
        if (telefono is not null
            && (await db.Clientes.AnyAsync(c => c.Telefono == telefono && c.Id != cliente, ct)
                || await db.ClientesContactos.AnyAsync(k => k.Telefono == telefono && k.Activo && k.Id != contacto, ct)))
        {
            throw new BusinessRuleException("telefono_en_uso", "Ese teléfono ya está registrado en otro cliente o contacto.");
        }

        return (datos, null);
    }

    /// <summary>Un solo principal: primero se quita la marca al anterior y el cliente toma su teléfono.</summary>
    private static async Task HacerPrincipalAsync(SitioDbContext db, Cliente cliente, ClienteContacto nuevo, CancellationToken ct)
    {
        await db.ClientesContactos.Where(k => k.ClienteId == cliente.Id && k.EsPrincipal && k.Id != nuevo.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(k => k.EsPrincipal, false), ct);
        nuevo.MarcarPrincipal(true);
        cliente.Editar(nuevo.Telefono!, cliente.Nombre, cliente.TipoVentaId);
        await db.SaveChangesAsync(ct);
    }

    private static async Task<List<ContactoResponse>> ListaAsync(SitioDbContext db, Guid cliente, CancellationToken ct) =>
        [.. (await db.ClientesContactos.AsNoTracking().Where(k => k.ClienteId == cliente)
                .OrderByDescending(k => k.EsPrincipal).ThenBy(k => k.Nombre).ToListAsync(ct))
            .Select(k => new ContactoResponse(k.Id, k.Nombre, k.Telefono, k.Correo, k.RecibeFacturas, k.EsPrincipal,
                k.Estado.ToString().ToLowerInvariant(), k.Activo))];
}
