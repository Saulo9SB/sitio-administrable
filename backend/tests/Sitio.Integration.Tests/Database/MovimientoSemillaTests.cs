using Sitio.Infrastructure.Persistence.Seeds;
using static Sitio.Integration.Tests.Database.SucursalAlmacenTests;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-024 (movimientos de inventario append-only) y DB-017 (semilla de roles y permisos).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class MovimientoSemillaTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private static readonly string Base = SqlEmpresa() + SqlSucursal("CENTRO", "Sucursal Centro") + ProductoTests.SqlProducto("Martillo", "martillo");
    private const string Centro = "(SELECT id FROM sucursal WHERE abreviatura = 'CENTRO')";

    private static string Movimiento(string tipo, string cantidad, string? motivo = null, string sucursal = Centro) =>
        "INSERT INTO movimiento_inventario (sucursal_id, almacen_id, producto_id, tipo, cantidad, motivo, usuario) " +
        $"VALUES ({sucursal}, (SELECT a.id FROM almacen a JOIN sucursal s ON s.id = a.sucursal_id WHERE s.abreviatura = 'CENTRO'), md5('producto:martillo')::uuid, '{tipo}', {cantidad}, {(motivo is null ? "NULL" : $"'{motivo}'")}, 'almacen@negocio.mx');";

    // ---- DB-024 ----

    [Fact]
    public Task Entry_is_accepted() => AssertAcceptedAsync(Base + Movimiento("entrada", "12.5"));

    [Fact]
    public Task Negative_adjustment_with_reason_is_accepted() => AssertAcceptedAsync(Base + Movimiento("ajuste", "-2", "Merma por rotura"));

    [Fact]
    public Task Adjustment_without_reason_is_rejected() =>
        AssertRejectedByAsync("ck_movimiento_inventario_ajuste_con_motivo", Base + Movimiento("ajuste", "-2"));

    [Theory]
    [InlineData("entrada", "-1")]
    [InlineData("venta", "0")]
    public Task Only_adjustments_can_subtract_and_nothing_is_zero(string tipo, string cantidad) =>
        AssertRejectedByAsync("ck_movimiento_inventario_cantidad", Base + Movimiento(tipo, cantidad));

    [Fact]
    public Task Warehouse_must_belong_to_the_branch() => AssertRejectedByAsync(
        "ck_movimiento_almacen_sucursal",
        Base + SqlSucursal("NORTE", "Sucursal Norte") + Movimiento("entrada", "1", sucursal: "(SELECT id FROM sucursal WHERE abreviatura = 'NORTE')"));

    [Theory]
    [InlineData("UPDATE movimiento_inventario SET cantidad = 99;")]
    [InlineData("DELETE FROM movimiento_inventario;")]
    public Task Movements_cannot_be_changed_by_anyone(string sql) => AssertRejectedAsync("23001", Base + Movimiento("entrada", "1") + sql);

    [Fact]
    public Task Admin_api_gets_permission_denied_on_update() => AssertRejectedAsync(
        "42501", Base + Movimiento("entrada", "1") + "GRANT rol_admin_api TO CURRENT_USER; SET LOCAL ROLE rol_admin_api; UPDATE movimiento_inventario SET cantidad = 5;");

    [Fact]
    public Task Admin_api_can_insert_movements() => AssertAcceptedAsync(
        Base + "GRANT rol_admin_api TO CURRENT_USER; SET LOCAL ROLE rol_admin_api;" + Movimiento("entrada", "3"));

    // ---- DB-017 ----

    [Fact]
    public Task Seed_matches_the_minimum_role_matrix() => InRollbackAsync(async sql =>
    {
        Assert.Equal(4L, await sql.ScalarAsync<long>("SELECT count(*) FROM rol"));
        Assert.Equal("productos.ver,inventario.ver,inventario.ajustar".Split(',').Order().Aggregate((a, b) => a + "," + b),
            await sql.ScalarAsync<string>("SELECT string_agg(permiso, ',' ORDER BY permiso) FROM rol_permiso WHERE rol_id = md5('rol:almacenista')::uuid"));
        Assert.Equal(0L, await sql.ScalarAsync<long>("SELECT count(*) FROM rol_permiso rp JOIN rol r ON r.id = rp.rol_id WHERE r.es_sistema"));
    });

    [Fact]
    public Task Reapplying_the_seed_does_not_duplicate() => InRollbackAsync(async sql =>
    {
        var antes = await sql.ScalarAsync<long>("SELECT (SELECT count(*) FROM rol) * 1000 + (SELECT count(*) FROM rol_permiso) + (SELECT count(*) FROM permiso) * 100000");
        await sql.ExecAsync(SeguridadSeed.UpsertSql());
        await sql.ExecAsync(SeguridadSeed.UpsertSql());
        Assert.Equal(antes, await sql.ScalarAsync<long>("SELECT (SELECT count(*) FROM rol) * 1000 + (SELECT count(*) FROM rol_permiso) + (SELECT count(*) FROM permiso) * 100000"));
    });
}
