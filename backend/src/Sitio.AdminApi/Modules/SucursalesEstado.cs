using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Common;
using Sitio.Domain.Tienda;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

public sealed record DesactivarSucursal(bool Confirmar, string? Motivo);

public sealed record DependenciaAlmacen(Guid Id, string Codigo, string Nombre);

public sealed record DependenciaPedido(Guid Id, string Folio, string EstadoPago, string EstadoEntrega);

public sealed record DependenciaUsuario(Guid Id, string Nombre, string? Correo);

public sealed record DependenciasSucursal(IReadOnlyList<DependenciaAlmacen> Almacenes, IReadOnlyList<DependenciaPedido> PedidosPendientes,
    IReadOnlyList<DependenciaUsuario> Usuarios);

/// <summary>
/// API-013: desactivar una sucursal revisando lo que depende de ella. Sin <c>confirmar</c> solo
/// devuelve las dependencias (almacenes activos, pedidos pendientes y usuarios asignados). Con
/// <c>confirmar</c> y un motivo, desactiva la sucursal y sus almacenes; desde ese momento no
/// aparece en el sitio (v_public_sucursal) y no recibe pedidos. Si quedan pedidos pendientes, el
/// encargado debe resolverlos primero (entregarlos o cancelarlos) → 409.
/// </summary>
public static partial class SucursalesEstado
{
    public const int MotivoMaxLength = 200;

    public static RouteGroupBuilder MapSucursalesEstado(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        var sucursales = admin.MapGroup("/sucursales").WithTags("sucursales");

        sucursales.MapPost("/{id:guid}/desactivar", async Task<IResult> (Guid id, DesactivarSucursal cmd, SitioDbContext db,
            ILoggerFactory logs, ICurrentUser usuario, CancellationToken ct) =>
        {
            var sucursal = await db.Sucursales.SingleOrDefaultAsync(s => s.Id == id, ct);
            if (sucursal is null)
            {
                return ApiResults.NoEncontrado("La sucursal no existe.");
            }

            var dependencias = await DependenciasAsync(db, id, ct);
            if (!cmd.Confirmar)
            {
                return TypedResults.Ok(dependencias);
            }

            var motivo = Normalizar.Texto(cmd.Motivo);
            if (motivo is null || motivo.Length > MotivoMaxLength)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["motivo"] = [$"Escribe por qué se desactiva (hasta {MotivoMaxLength} caracteres)."],
                }, title: "Hay datos por corregir.");
            }

            if (dependencias.PedidosPendientes.Count > 0)
            {
                return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "La operación no se puede completar.",
                    detail: "La sucursal tiene pedidos pendientes: entrégalos o cancélalos antes de desactivarla.",
                    extensions: new Dictionary<string, object?>
                    {
                        ["code"] = "sucursal_con_pedidos_pendientes",
                        ["pedidos"] = dependencias.PedidosPendientes,
                    });
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            sucursal.CambiarEstado(false);
            await db.SaveChangesAsync(ct);
            // Primero la sucursal: el A01 solo se desactiva con la sucursal inactiva (DB-015).
            foreach (var almacen in await db.Almacenes.Where(a => a.SucursalId == id && a.Activo).ToListAsync(ct))
            {
                almacen.CambiarEstado(false);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            var logger = logs.CreateLogger("Sitio.Sucursales");
            var quien = usuario.UserName ?? "system";
            LogDesactivada(logger, id, quien, motivo);
            return TypedResults.Ok(new { sucursal.Id, sucursal.Activa, almacenesDesactivados = dependencias.Almacenes.Count, motivo });
        });

        sucursales.MapPost("/{id:guid}/activar", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
        {
            var sucursal = await db.Sucursales.SingleOrDefaultAsync(s => s.Id == id, ct);
            if (sucursal is null)
            {
                return ApiResults.NoEncontrado("La sucursal no existe.");
            }

            sucursal.CambiarEstado(true);
            // Se reactiva su A01 para que pueda vender; los demás almacenes se activan uno por uno.
            if (await db.Almacenes.SingleOrDefaultAsync(a => a.SucursalId == id && a.EsPrincipal, ct) is { } principal)
            {
                principal.CambiarEstado(true);
            }

            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(new { sucursal.Id, sucursal.Activa });
        });

        return admin;
    }

    private static async Task<DependenciasSucursal> DependenciasAsync(SitioDbContext db, Guid id, CancellationToken ct)
    {
        var almacenes = await db.Almacenes.AsNoTracking().Where(a => a.SucursalId == id && a.Activo).OrderBy(a => a.Codigo)
            .Select(a => new DependenciaAlmacen(a.Id, a.Codigo, a.Nombre)).ToListAsync(ct);
        var pendientes = (await db.Pedidos.AsNoTracking()
                .Where(p => p.SucursalId == id && p.EstadoEntrega != EstadoEntrega.Entregado && p.EstadoEntrega != EstadoEntrega.Cancelado)
                .OrderBy(p => p.Folio).Take(100).ToListAsync(ct))
            .Select(p => new DependenciaPedido(p.Id, p.FolioTexto, p.EstadoPago.ToString(), p.EstadoEntrega.ToString())).ToList();
        var usuarios = await db.Users.AsNoTracking().Where(u => u.SucursalId == id && u.Activo).OrderBy(u => u.Nombre)
            .Select(u => new DependenciaUsuario(u.Id, u.Nombre, u.Email)).ToListAsync(ct);
        return new DependenciasSucursal(almacenes, pendientes, usuarios);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sucursal {Sucursal} desactivada por {Usuario}: {Motivo}")]
    private static partial void LogDesactivada(ILogger logger, Guid sucursal, string usuario, string motivo);
}
