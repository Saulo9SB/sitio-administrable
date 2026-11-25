using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Domain.Empresas;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-013 (sucursal), DB-014 (almacén y A01 automático) y DB-015 (protección del A01).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class SucursalAlmacenTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    internal static string SqlEmpresa(string clave = "e1", string rfc = "FTO150312AB1") =>
        "INSERT INTO empresa (id, abreviatura, razon_social, tipo_persona, rfc, regimen_fiscal, uso_cfdi, codigo_postal_fiscal, activa, created_at, updated_at, updated_by) " +
        $"VALUES (md5('empresa:{clave}')::uuid, upper('{clave}'), upper('EMPRESA {clave}'), 'moral', '{rfc}', '601', 'G03', '37000', true, now(), now(), 'prueba');";

    internal static string SqlSucursal(string abreviatura, string nombre, string empresa = "e1", bool activa = true) =>
        "INSERT INTO sucursal (id, empresa_id, abreviatura, nombre, activa, created_at, updated_at, updated_by) " +
        $"VALUES (md5(random()::text || clock_timestamp()::text)::uuid, md5('empresa:{empresa}')::uuid, '{abreviatura}', '{nombre}', {(activa ? "true" : "false")}, now(), now(), 'prueba');";

    private const string Centro = "(SELECT id FROM sucursal WHERE abreviatura = 'CENTRO' AND empresa_id = md5('empresa:e1')::uuid)";
    private static readonly string Base = SqlEmpresa() + SqlSucursal("CENTRO", "Sucursal Centro");

    // ---- DB-013 ----

    [Fact]
    public Task Same_abbreviation_in_another_company_is_accepted() => AssertAcceptedAsync(
        Base + SqlEmpresa("e2", "OTR150312AB1") + SqlSucursal("CENTRO", "Sucursal Centro", "e2"));

    [Fact]
    public Task Repeated_abbreviation_in_the_same_company_is_rejected() =>
        AssertRejectedByAsync("ix_sucursal_empresa_id_abreviatura", Base + SqlSucursal("CENTRO", "Otra"));

    [Fact]
    public Task Repeated_normalized_name_in_the_same_company_is_rejected() =>
        AssertRejectedByAsync("ux_sucursal_empresa_nombre", Base + SqlSucursal("NORTE", "SUCURSAL CÉNTRO"));

    [Theory]
    [InlineData("telefono", "'477-123'", "ck_sucursal_telefono")]
    [InlineData("codigo_postal", "'3700A'", "ck_sucursal_codigo_postal")]
    [InlineData("mapa_url", "'http://maps.google.com'", "ck_sucursal_mapa_url")]
    [InlineData("abreviatura", "'centro'", "ck_sucursal_abreviatura")]
    public Task Invalid_branch_fields_are_rejected(string campo, string valor, string restriccion) =>
        AssertRejectedByAsync(restriccion, Base + $"UPDATE sucursal SET {campo} = {valor};");

    // ---- DB-014 ----

    [Fact]
    public Task Inserting_a_branch_creates_its_A01() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Base);
        Assert.Equal("A01|Almacén principal|true|true", await sql.ScalarAsync<string>(
            $"SELECT codigo || '|' || nombre || '|' || es_principal || '|' || activo FROM almacen WHERE sucursal_id = {Centro}"));
    });

    [Fact]
    public async Task Ef_core_insert_also_creates_A01_and_rollback_leaves_no_orphan()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        var empresaId = Guid.CreateVersion7();
        Guid sucursalId;

        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO empresa (id, abreviatura, razon_social, tipo_persona, rfc, regimen_fiscal, uso_cfdi, codigo_postal_fiscal, activa, created_at, updated_at, updated_by) VALUES ({empresaId}, 'EFX', 'EMPRESA EF', 'moral', 'EFX150312AB1', '601', 'G03', '37000', true, now(), now(), 'prueba')");
            var sucursal = new Sucursal(empresaId, "NORTE", "Sucursal Norte");
            sucursalId = sucursal.Id;
            context.Sucursales.Add(sucursal);
            await context.SaveChangesAsync();

            var a01 = await context.Almacenes.SingleAsync(a => a.SucursalId == sucursalId);
            Assert.True(a01.EsPrincipal);
            Assert.Equal(Almacen.CodigoPrincipal, a01.Codigo);
            await transaction.RollbackAsync();
        }

        Assert.False(await context.Almacenes.AnyAsync(a => a.SucursalId == sucursalId));
    }

    [Fact]
    public Task Second_main_warehouse_is_rejected() => AssertRejectedAsync(
        "23514",
        Base + $"INSERT INTO almacen (id, sucursal_id, codigo, nombre, es_principal, activo, created_at, updated_at, updated_by) VALUES (md5('a2')::uuid, {Centro}, 'A02', 'Otro', true, true, now(), now(), 'prueba');");

    [Fact]
    public Task Additional_warehouse_is_accepted() => AssertAcceptedAsync(
        Base + $"INSERT INTO almacen (id, sucursal_id, codigo, nombre, es_principal, activo, created_at, updated_at, updated_by) VALUES (md5('a2')::uuid, {Centro}, 'A02', 'Bodega', false, true, now(), now(), 'prueba');");

    [Fact]
    public Task A01_code_is_reserved_for_the_main_warehouse() => AssertRejectedByAsync(
        "ck_almacen_principal_a01",
        Base + $"INSERT INTO almacen (id, sucursal_id, codigo, nombre, es_principal, activo, created_at, updated_at, updated_by) VALUES (md5('a2')::uuid, {Centro}, 'A01', 'Copia', false, true, now(), now(), 'prueba');");

    // ---- DB-015 ----

    private static string A01(string set) => $"UPDATE almacen SET {set} WHERE sucursal_id = {Centro} AND codigo = 'A01';";

    [Fact]
    public async Task Changing_the_A01_code_is_rejected_with_a_clear_message()
    {
        var error = await ViolationAsync(Base + A01("codigo = 'A09', es_principal = false"));
        Assert.Equal("ck_almacen_principal_codigo", error.ConstraintName);
        Assert.Equal("El almacén principal no puede cambiar de código", error.MessageText);
    }

    [Fact]
    public Task A01_cannot_stop_being_main() =>
        AssertRejectedByAsync("ck_almacen_principal_marca", Base + A01("es_principal = false"));

    [Fact]
    public Task A01_cannot_be_deactivated_while_the_branch_is_active() =>
        AssertRejectedByAsync("ck_almacen_principal_activo", Base + A01("activo = false"));

    [Fact]
    public Task A01_can_be_deactivated_when_the_branch_is_inactive() => AssertAcceptedAsync(
        Base + $"UPDATE sucursal SET activa = false WHERE id = {Centro};" + A01("activo = false"));

    [Fact]
    public Task A01_can_be_renamed() => AssertAcceptedAsync(Base + A01("nombre = 'Bodega central'"));

    [Fact]
    public Task Warehouses_are_never_deleted() =>
        AssertRejectedByAsync("ck_almacen_no_borrar", Base + $"DELETE FROM almacen WHERE sucursal_id = {Centro};");

    [Fact]
    public Task Branch_with_warehouses_cannot_be_deleted() =>
        AssertRejectedAsync("23503", Base + $"DELETE FROM sucursal WHERE id = {Centro};");
}
