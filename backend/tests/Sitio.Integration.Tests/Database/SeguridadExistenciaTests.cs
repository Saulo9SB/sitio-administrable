using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Domain.Auditoria;
using Sitio.Infrastructure.Identity;
using Sitio.Infrastructure.Persistence;
using static Sitio.Integration.Tests.Database.SucursalAlmacenTests;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-016 (usuarios, roles y permisos) y DB-023 (existencias).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class SeguridadExistenciaTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private const string RolAdmin = "md5('rol:administrador')::uuid";
    private const string RolVendedor = "md5('rol:vendedor')::uuid";
    private const string Centro = "(SELECT id FROM sucursal WHERE abreviatura = 'CENTRO')";

    private static string Usuario(string correo, string rol, string sucursal) =>
        "INSERT INTO usuario (id, nombre, rol_id, sucursal_id, activo, user_name, normalized_user_name, email, normalized_email, email_confirmed, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count, created_at, updated_at, updated_by) " +
        $"VALUES (md5('{correo}')::uuid, 'Persona', {rol}, {sucursal}, true, '{correo}', upper('{correo}'), '{correo}', upper('{correo}'), true, false, false, true, 0, now(), now(), 'prueba');";

    private static readonly string Base = SqlEmpresa() + SqlSucursal("CENTRO", "Sucursal Centro");

    // ---- DB-016 ----

    [Fact]
    public Task Seed_has_the_system_role_and_factory_roles() => InRollbackAsync(async sql =>
    {
        Assert.Equal("Administrador", await sql.ScalarAsync<string>("SELECT string_agg(nombre, ',') FROM rol WHERE es_sistema"));
        Assert.Equal("Almacenista,Encargado,Vendedor", await sql.ScalarAsync<string>("SELECT string_agg(nombre, ',' ORDER BY nombre) FROM rol WHERE NOT es_sistema"));
        Assert.Equal(16L, await sql.ScalarAsync<long>("SELECT count(*) FROM permiso"));
    });

    [Fact]
    public Task Non_admin_without_branch_is_rejected() =>
        AssertRejectedByAsync("ck_usuario_sucursal_obligatoria", Usuario("ana@negocio.mx", RolVendedor, "NULL"));

    [Fact]
    public Task Non_admin_with_branch_is_accepted() =>
        AssertAcceptedAsync(Base + Usuario("ana@negocio.mx", RolVendedor, Centro));

    [Fact]
    public Task Admin_has_no_branch() =>
        AssertRejectedByAsync("ck_usuario_admin_sin_sucursal", Base + Usuario("admin@negocio.mx", RolAdmin, Centro));

    [Fact]
    public Task Admin_without_branch_is_accepted() => AssertAcceptedAsync(Usuario("admin@negocio.mx", RolAdmin, "NULL"));

    [Fact]
    public Task Unknown_permission_fails_by_fk() => AssertRejectedByAsync(
        "fk_rol_permiso_permiso_permiso", $"INSERT INTO rol_permiso (rol_id, permiso) VALUES ({RolVendedor}, 'naves.despegar');");

    [Theory]
    [InlineData("DELETE FROM rol WHERE es_sistema;")]
    [InlineData("UPDATE rol SET es_sistema = false WHERE es_sistema;")]
    [InlineData("UPDATE rol SET activo = false WHERE es_sistema;")]
    [InlineData("UPDATE rol SET es_sistema = true WHERE nombre = 'Vendedor';")]
    public Task System_role_is_protected(string sql) => AssertRejectedByAsync("ck_rol_sistema", sql);

    [Fact]
    public Task Branch_manager_must_be_an_existing_user() => AssertRejectedByAsync(
        "fk_sucursal_usuario_encargado_id", Base + $"UPDATE sucursal SET encargado_id = md5('nadie')::uuid WHERE id = {Centro};");

    [Fact]
    public async Task Password_hash_never_reaches_the_audit_log()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var adminRol = await context.Roles.SingleAsync(r => r.EsSistema);
        var usuario = new Usuario
        {
            Nombre = "Dueña", RolId = adminRol.Id, UserName = "propietaria@negocio.mx", NormalizedUserName = "PROPIETARIA@NEGOCIO.MX",
            Email = "propietaria@negocio.mx", PasswordHash = "HASH-SECRETO", SecurityStamp = "SELLO-SECRETO",
        };
        context.Users.Add(usuario);
        await context.SaveChangesAsync();

        var alta = await context.AuditLog.SingleAsync(a => a.Entidad == "usuario" && a.EntidadId == usuario.Id.ToString());

        Assert.Equal(AccionAuditoria.Alta, alta.Accion);
        Assert.Contains("propietaria@negocio.mx", alta.Despues, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRETO", alta.Despues, StringComparison.Ordinal);
        Assert.NotEqual(default, usuario.CreatedAt);
        await transaction.RollbackAsync();
    }

    // ---- DB-023 ----

    private static string Existencia(decimal stock, decimal reservado) =>
        SqlProductoBase + Base +
        "INSERT INTO existencia (producto_id, almacen_id, stock, reservado, minimo, created_at, updated_at, updated_by) " +
        $"VALUES (md5('producto:martillo')::uuid, (SELECT id FROM almacen WHERE codigo = 'A01'), {stock.ToString(System.Globalization.CultureInfo.InvariantCulture)}, {reservado.ToString(System.Globalization.CultureInfo.InvariantCulture)}, 2, now(), now(), 'prueba');";

    private static readonly string SqlProductoBase = ProductoTests.SqlProducto("Martillo", "martillo");

    [Fact]
    public Task Available_is_stock_minus_reserved() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Existencia(10.5m, 3.25m));
        Assert.Equal(7.25m, await sql.ScalarAsync<decimal>("SELECT disponible FROM v_existencia"));
    });

    [Fact]
    public Task Reserved_above_stock_is_rejected() =>
        AssertRejectedByAsync("ck_existencia_reservado_stock", Existencia(5, 3) + "UPDATE existencia SET reservado = 6;");

    [Fact]
    public Task Negative_stock_is_rejected() => AssertRejectedAsync("23514", Existencia(5, 0) + "UPDATE existencia SET stock = -1;");

    [Fact]
    public Task Same_product_and_warehouse_twice_is_rejected() =>
        AssertRejectedByAsync("pk_existencia", Existencia(1, 0) + Existencia(1, 0).Replace(SqlProductoBase + Base, string.Empty, StringComparison.Ordinal));
}
