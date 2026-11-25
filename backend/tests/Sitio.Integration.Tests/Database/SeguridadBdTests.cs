using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Domain.Auditoria;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>
/// DB-003 (roles con privilegios mínimos), DB-033 (bitácora append-only) y DB-048 (vista pública
/// del tema). Las pruebas de privilegios se hacen miembro del rol y lo asumen con
/// <c>SET LOCAL ROLE</c> dentro de la transacción revertida.
/// </summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class SeguridadBdTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private const string InsufficientPrivilege = "42501";

    private static string ComoRol(string rol, string sql) => $"GRANT {rol} TO CURRENT_USER; SET LOCAL ROLE {rol}; {sql}";

    private static string Auditoria(string accion, string antes, string despues) =>
        "INSERT INTO audit_log (entidad, entidad_id, accion, antes, despues, usuario) " +
        $"VALUES ('producto', '0193f7a2-0000-7000-8000-000000000001', '{accion}', {antes}, {despues}, 'admin@negocio.mx');";

    private static readonly string AltaAuditoria = Auditoria("alta", "NULL", "'{\"nombre\":\"Martillo\"}'");

    // ---- DB-003 ----

    [Fact]
    public Task Roles_exist_and_cannot_log_in() => InRollbackAsync(async sql =>
        Assert.Equal(3L, await sql.ScalarAsync<long>(
            "SELECT count(*) FROM pg_roles WHERE rolname IN ('rol_admin_api', 'rol_public', 'rol_cron') AND NOT rolcanlogin AND NOT rolsuper")));

    [Fact]
    public Task Public_role_has_no_privilege_on_any_table() => InRollbackAsync(async sql =>
        Assert.Equal(0L, await sql.ScalarAsync<long>(
            "SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace " +
            "WHERE n.nspname = current_schema() AND c.relkind IN ('r', 'p') " +
            "AND (has_table_privilege('rol_public', c.oid, 'SELECT, INSERT, UPDATE, DELETE, TRUNCATE') " +
            "  OR has_table_privilege('rol_cron', c.oid, 'SELECT, INSERT, UPDATE, DELETE, TRUNCATE'))")));

    [Fact]
    public Task Public_role_cannot_read_a_table() =>
        AssertRejectedAsync(InsufficientPrivilege, ComoRol("rol_public", "SELECT 1 FROM marca;"));

    [Fact]
    public Task Public_role_cannot_read_theme_tables() =>
        AssertRejectedAsync(InsufficientPrivilege, ComoRol("rol_public", "SELECT 1 FROM tema_configuracion;"));

    [Fact]
    public Task Admin_api_can_write_app_tables_and_use_the_sku_sequence() => AssertAcceptedAsync(ComoRol("rol_admin_api",
        "INSERT INTO marca (id, nombre, slug, activa, orden, created_at, updated_at, updated_by) VALUES (md5('rol-marca')::uuid, 'Rosal', 'rosal', true, 0, now(), now(), 'prueba');" +
        "INSERT INTO producto (id, nombre, slug, estado, vender_en_linea, created_at, updated_at, updated_by) VALUES (md5('rol-producto')::uuid, 'Ramo', 'ramo', 'borrador', false, now(), now(), 'prueba');" +
        "UPDATE marca SET orden = 1 WHERE slug = 'rosal'; DELETE FROM producto WHERE slug = 'ramo';" +
        "UPDATE site_settings SET title = 'Florería Pétalos';"));

    [Fact]
    public Task Admin_api_cannot_modify_sat_catalogs() => AssertRejectedAsync(InsufficientPrivilege, ComoRol("rol_admin_api",
        "UPDATE sat_clave_prod_serv SET descripcion = 'x' WHERE clave = '27111600';"));

    [Fact]
    public Task Admin_api_can_read_sat_catalogs() =>
        AssertAcceptedAsync(ComoRol("rol_admin_api", "SELECT count(*) FROM sat_clave_prod_serv;"));

    [Fact]
    public Task Admin_api_cannot_read_migration_history() => AssertRejectedAsync(InsufficientPrivilege, ComoRol("rol_admin_api",
        "SELECT 1 FROM \"__EFMigrationsHistory\";"));

    [Theory]
    [InlineData("site_settings")]
    [InlineData("store_settings")]
    [InlineData("metodo_pago")]
    public Task Admin_api_cannot_delete_fixed_rows(string tabla) =>
        AssertRejectedAsync(InsufficientPrivilege, ComoRol("rol_admin_api", $"DELETE FROM {tabla};"));

    [Fact]
    public Task Tables_created_by_later_migrations_get_admin_privileges() => InRollbackAsync(async sql =>
        Assert.True(await sql.ScalarAsync<bool>("SELECT has_table_privilege('rol_admin_api', 'audit_log', 'INSERT')")));

    // ---- DB-033 ----

    [Fact]
    public Task Admin_api_can_append_to_audit_log() => AssertAcceptedAsync(ComoRol("rol_admin_api", AltaAuditoria));

    [Theory]
    [InlineData("UPDATE audit_log SET usuario = 'otro';")]
    [InlineData("DELETE FROM audit_log;")]
    public Task Admin_api_cannot_change_audit_log(string sql) =>
        AssertRejectedAsync(InsufficientPrivilege, ComoRol("rol_admin_api", AltaAuditoria + sql));

    [Theory]
    [InlineData("UPDATE audit_log SET usuario = 'otro';")]
    [InlineData("DELETE FROM audit_log;")]
    [InlineData("TRUNCATE audit_log;")]
    public Task Not_even_the_owner_can_change_audit_log(string sql) => AssertRejectedAsync("23001", AltaAuditoria + sql);

    [Theory]
    [InlineData("alta", "'{}'", "'{}'")]       // alta con "antes"
    [InlineData("baja", "'{}'", "'{}'")]       // baja con "después"
    [InlineData("cambio", "NULL", "'{}'")]     // cambio sin "antes"
    public Task Audit_states_must_match_the_action(string accion, string antes, string despues) =>
        AssertRejectedByAsync("ck_audit_log_estados", Auditoria(accion, antes, despues));

    [Fact]
    public Task Unknown_audit_action_is_rejected() =>
        AssertRejectedByAsync("ck_audit_log_accion", Auditoria("borrado", "'{}'", "NULL"));

    [Fact]
    public async Task Ef_core_appends_audit_rows_in_order()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var ahora = DateTime.UtcNow;
        context.AuditLog.AddRange(
            new AuditLog("producto", "p1", AccionAuditoria.Alta, null, """{"precio":189}""", "admin", ahora),
            new AuditLog("producto", "p1", AccionAuditoria.Desactivacion, """{"estado":"publicado"}""", """{"estado":"inactivo"}""", "admin", ahora.AddSeconds(1)));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var historial = await context.AuditLog.Where(a => a.EntidadId == "p1").OrderBy(a => a.Id).ToListAsync();

        Assert.Equal([AccionAuditoria.Alta, AccionAuditoria.Desactivacion], historial.Select(a => a.Accion));
        Assert.Contains("189", historial[0].Despues, StringComparison.Ordinal);
        await transaction.RollbackAsync();
    }

    // ---- DB-048 ----

    [Fact]
    public Task Public_role_reads_the_theme_view() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(ComoRol("rol_public", string.Empty));
        Assert.Equal("base:#1d4f80:#dd620b", await sql.ScalarAsync<string>(
            "SELECT paleta_clave || ':' || color_marca || ':' || color_acento FROM v_public_tema;"));
    });

    [Fact]
    public Task Custom_colors_override_the_palette() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync("UPDATE tema_configuracion SET color_marca = '#123456';");
        Assert.Equal("#123456:#dd620b", await sql.ScalarAsync<string>(
            "SELECT color_marca || ':' || color_acento FROM v_public_tema;"));
    });

    [Fact]
    public Task Theme_view_has_one_row_without_audit_columns() => InRollbackAsync(async sql =>
    {
        Assert.Equal(1L, await sql.ScalarAsync<long>("SELECT count(*) FROM v_public_tema"));
        Assert.Equal(
            "color_acento,color_marca,logo_alt,logo_clave,paleta_clave,updated_at",
            await sql.ScalarAsync<string>(
                "SELECT string_agg(column_name, ',' ORDER BY column_name) FROM information_schema.columns " +
                "WHERE table_schema = current_schema() AND table_name = 'v_public_tema'"));
    });

    [Fact]
    public Task Theme_view_is_read_only_for_both_roles() => InRollbackAsync(async sql =>
        Assert.False(await sql.ScalarAsync<bool>(
            "SELECT has_table_privilege('rol_admin_api', 'v_public_tema', 'INSERT, UPDATE, DELETE') " +
            "OR has_table_privilege('rol_public', 'v_public_tema', 'INSERT, UPDATE, DELETE')")));
}
