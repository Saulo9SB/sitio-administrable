using Microsoft.EntityFrameworkCore;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

public sealed record ExistenciaResponse(
    Guid ProductoId, string ProductoNombre, string Sku, Guid AlmacenId, string AlmacenCodigo, string AlmacenNombre,
    Guid SucursalId, decimal Stock, decimal Reservado, decimal Disponible, decimal Minimo, bool BajoMinimo);

/// <summary>
/// API-041: existencias por producto y almacén. El filtro global por sucursal (SEC-009) hace que un
/// usuario solo vea las de su sucursal sin que este endpoint tenga que filtrar.
/// </summary>
public static class InventarioEndpoints
{
    public static RouteGroupBuilder MapInventario(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);

        admin.MapGet("/inventory", async (Guid? producto, Guid? almacen, SitioDbContext db, CancellationToken ct) =>
        {
            var consulta =
                from e in db.Existencias.AsNoTracking()
                join a in db.Almacenes.AsNoTracking() on e.AlmacenId equals a.Id
                join p in db.Productos.AsNoTracking() on e.ProductoId equals p.Id
                where (producto == null || e.ProductoId == producto) && (almacen == null || e.AlmacenId == almacen)
                orderby p.Nombre, a.Codigo
                select new ExistenciaResponse(
                    p.Id, p.Nombre, p.Sku, a.Id, a.Codigo, a.Nombre, a.SucursalId,
                    e.Stock, e.Reservado, e.Stock - e.Reservado, e.Minimo, e.Stock - e.Reservado < e.Minimo);
            return TypedResults.Ok(await consulta.Take(1000).ToListAsync(ct));
        }).WithTags("inventario");

        return admin;
    }
}
