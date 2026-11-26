using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Domain.Clientes;
using Sitio.Domain.Common;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

public sealed record ContactoPendienteResponse(
    Guid Id, Guid ClienteId, string ClienteNombre, string Nombre, string? Telefono, string? Correo, bool RecibeFacturas,
    string Estado, DateTime CreatedAt);

/// <summary>
/// API-064: contactos que el sitio público agregó como pendientes (doc 05 §4). El admin confirma que
/// son del cliente (aprobado: ya sirven para facturar) o los rechaza (se conserva el registro y se
/// libera el teléfono). Permisos clientes.ver / clientes.editar (regla <c>/api/admin/contacts</c>).
/// </summary>
public static class ContactosPendientesEndpoints
{
    public const string Resuelto = "contacto_resuelto";

    public static RouteGroupBuilder MapContactosPendientes(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        var contactos = admin.MapGroup("/contacts").WithTags("contactos");

        contactos.MapGet("/pending", async (SitioDbContext db, CancellationToken ct) =>
        {
            var pendientes = await db.ClientesContactos.AsNoTracking()
                .Where(k => k.Estado == EstadoContacto.Pendiente && k.Activo)
                .Join(db.Clientes.Where(c => c.Activo), k => k.ClienteId, c => c.Id, (k, c) => new { k, c.Nombre })
                .OrderBy(x => x.k.CreatedAt)
                .ToListAsync(ct);
            return TypedResults.Ok(pendientes.Select(x => Respuesta(x.k, x.Nombre)).ToList());
        });

        contactos.MapPost("/{id:guid}/approve", (Guid id, SitioDbContext db, CancellationToken ct) => ResolverAsync(id, aprobar: true, db, ct));
        contactos.MapPost("/{id:guid}/reject", (Guid id, SitioDbContext db, CancellationToken ct) => ResolverAsync(id, aprobar: false, db, ct));

        return admin;
    }

    private static async Task<IResult> ResolverAsync(Guid id, bool aprobar, SitioDbContext db, CancellationToken ct)
    {
        var contacto = await db.ClientesContactos.SingleOrDefaultAsync(k => k.Id == id, ct);
        if (contacto is null)
        {
            return ApiResults.NoEncontrado("El contacto no existe.");
        }

        if (contacto.Estado != EstadoContacto.Pendiente)
        {
            throw new BusinessRuleException(Resuelto, "El contacto ya fue aprobado o rechazado.");
        }

        if (aprobar)
        {
            contacto.Aprobar();
        }
        else
        {
            contacto.Rechazar();
        }

        await db.SaveChangesAsync(ct);
        var cliente = await db.Clientes.AsNoTracking().Where(c => c.Id == contacto.ClienteId).Select(c => c.Nombre).SingleAsync(ct);
        return TypedResults.Ok(Respuesta(contacto, cliente));
    }

    private static ContactoPendienteResponse Respuesta(ClienteContacto k, string clienteNombre) => new(
        k.Id, k.ClienteId, clienteNombre, k.Nombre, k.Telefono, k.Correo, k.RecibeFacturas, k.Estado.ToString().ToLowerInvariant(), k.CreatedAt);
}
