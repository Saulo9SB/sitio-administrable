using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sitio.AdminApi.Errors;
using Sitio.Application.Common;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

public sealed record ExistenciaResponse(
    Guid ProductoId, string ProductoNombre, string Sku, Guid AlmacenId, string AlmacenCodigo, string AlmacenNombre,
    Guid SucursalId, decimal Stock, decimal Reservado, decimal Disponible, decimal Minimo, bool BajoMinimo);

/// <summary>
/// API-041: existencias por producto y almacén. El filtro global por sucursal (SEC-009) hace que un
/// usuario solo vea las de su sucursal sin que este endpoint tenga que filtrar.
/// </summary>
public sealed record EntradaInventario(Guid ProductoId, Guid AlmacenId, decimal? Cantidad, string? Referencia);

public sealed record MinimoInventario(decimal? Minimo);

public static class InventarioEndpoints
{
    private static IQueryable<ExistenciaResponse> Consulta(SitioDbContext db, Guid? producto, Guid? almacen, bool soloAlertas = false) =>
        from e in db.Existencias.AsNoTracking()
        join a in db.Almacenes.AsNoTracking() on e.AlmacenId equals a.Id
        join p in db.Productos.AsNoTracking() on e.ProductoId equals p.Id
        where (producto == null || e.ProductoId == producto) && (almacen == null || e.AlmacenId == almacen)
        where !soloAlertas || (e.Minimo > 0 && e.Stock - e.Reservado <= e.Minimo)
        orderby p.Nombre, a.Codigo
        select new ExistenciaResponse(
            p.Id, p.Nombre, p.Sku, a.Id, a.Codigo, a.Nombre, a.SucursalId,
            e.Stock, e.Reservado, e.Stock - e.Reservado, e.Minimo, e.Stock - e.Reservado < e.Minimo);

    private static async Task<ExistenciaResponse?> ConsultarAsync(SitioDbContext db, Guid producto, Guid almacen, CancellationToken ct) =>
        await Consulta(db, producto, almacen).SingleOrDefaultAsync(ct);

    private static Microsoft.AspNetCore.Http.HttpResults.ValidationProblem Invalido(string campo, string mensaje) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensaje] }, title: "Hay datos por corregir.");

    public static RouteGroupBuilder MapInventario(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        admin.MapGet("/inventory", async (Guid? producto, Guid? almacen, SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await Consulta(db, producto, almacen).Take(1000).ToListAsync(ct))).WithTags("inventario");

        // API-042: entrada de mercancía. Pasa por fn_aplicar_movimiento (DB-025), que valida decimales
        // de la unidad y registra el movimiento. Un almacén que el usuario no ve (otra sucursal) → 403.
        admin.MapPost("/inventory/entries", async Task<IResult> (EntradaInventario cmd, SitioDbContext db, ICurrentUser usuario, CancellationToken ct) =>
        {
            if (cmd.Cantidad is not > 0)
            {
                return Invalido("cantidad", "La cantidad debe ser mayor que 0.");
            }

            if (!await db.Almacenes.AnyAsync(a => a.Id == cmd.AlmacenId && a.Activo, ct))
            {
                return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Sin acceso a ese almacén.",
                    detail: "El almacén no es de tu sucursal o está inactivo.");
            }

            var referencia = Normalizar.Texto(cmd.Referencia);
            var quien = usuario.UserName ?? "system";
            try
            {
                await db.Database.ExecuteSqlAsync(
                    $"SELECT fn_aplicar_movimiento({cmd.ProductoId}, {cmd.AlmacenId}, 'entrada', {cmd.Cantidad.Value}, {referencia}, {quien})", ct);
            }
            catch (PostgresException e) when (e.ConstraintName == "ck_movimiento_precision")
            {
                return Invalido("cantidad", "La cantidad tiene más decimales de los que permite la unidad del producto.");
            }
            catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
            {
                return Invalido("productoId", "El producto no existe.");
            }

            return TypedResults.Ok(await ConsultarAsync(db, cmd.ProductoId, cmd.AlmacenId, ct));
        }).WithTags("inventario");

        // API-045: existencia mínima por almacén y alertas de la sucursal.
        admin.MapPut("/inventory/{producto:guid}/{almacen:guid}/minimum", async Task<IResult> (Guid producto, Guid almacen, MinimoInventario cmd,
            SitioDbContext db, ICurrentUser usuario, CancellationToken ct) =>
        {
            if (cmd.Minimo is not >= 0)
            {
                return Invalido("minimo", "El mínimo no puede ser negativo.");
            }

            if (!await db.Almacenes.AnyAsync(a => a.Id == almacen, ct))
            {
                return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Sin acceso a ese almacén.");
            }

            var quien = usuario.UserName ?? "system";
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO existencia (producto_id, almacen_id, stock, reservado, minimo, created_at, updated_at, updated_by)
                VALUES ({producto}, {almacen}, 0, 0, {cmd.Minimo.Value}, now(), now(), {quien})
                ON CONFLICT (producto_id, almacen_id) DO UPDATE SET minimo = EXCLUDED.minimo, updated_at = now(), updated_by = EXCLUDED.updated_by
                """, ct);
            return TypedResults.Ok(await ConsultarAsync(db, producto, almacen, ct));
        }).WithTags("inventario");

        admin.MapGet("/inventory/alerts", async (SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await Consulta(db, null, null, soloAlertas: true).ToListAsync(ct)))
            .WithTags("inventario");

        return admin;
    }
}
