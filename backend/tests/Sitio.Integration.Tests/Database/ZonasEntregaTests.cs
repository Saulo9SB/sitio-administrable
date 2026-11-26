using static Sitio.Integration.Tests.Database.DatosPrueba;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-027: zonas de entrega por sucursal y sus códigos postales.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class ZonasEntregaTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private static string Zona(string clave, string sucursal, string nombre, string costo = "50", string minimo = "200") =>
        "INSERT INTO zona_entrega (id, sucursal_id, nombre, costo, minimo_compra, activa, created_at, updated_at, updated_by) " +
        $"VALUES ({Id("zona:" + clave)}, {sucursal}, '{nombre}', {costo}, {minimo}, true, now(), now(), 'qa');";

    private static string Cp(string zona, string cp, string? colonia = null) =>
        "INSERT INTO zona_entrega_cp (id, zona_id, cp, colonia) " +
        $"VALUES (gen_random_uuid(), {Id("zona:" + zona)}, '{cp}', {(colonia is null ? "NULL" : $"'{colonia}'")});";

    [Fact]
    public Task Zone_with_postal_codes_and_free_shipping_is_accepted() => AssertAcceptedAsync(
        Base + Zona("centro", Centro, "Centro", costo: "0", minimo: "0") + Cp("centro", "37000") + Cp("centro", "37020", "Bellavista"));

    [Fact]
    public Task Same_name_in_another_branch_is_accepted() => AssertAcceptedAsync(
        Base + Zona("c", Centro, "Zona 1") + Zona("n", Norte, "Zona 1"));

    [Fact]
    public Task Same_name_in_the_same_branch_is_rejected() => AssertRejectedByAsync(
        "ux_zona_entrega_nombre", Base + Zona("a", Centro, "Zona 1") + Zona("b", Centro, "Zona 1"));

    [Theory]
    [InlineData("-1", "0", "ck_zona_entrega_costo")]
    [InlineData("10", "-0.01", "ck_zona_entrega_minimo")]
    public Task Negative_cost_or_minimum_is_rejected(string costo, string minimo, string restriccion) =>
        AssertRejectedByAsync(restriccion, Base + Zona("z", Centro, "Zona", costo, minimo));

    [Fact]
    public Task Zone_without_branch_is_rejected() => AssertRejectedAsync(
        "23502", Base + Zona("z", "NULL", "Sin sucursal"));

    [Fact]
    public Task Zone_of_unknown_branch_is_rejected() => AssertRejectedAsync(
        "23503", Base + Zona("z", "gen_random_uuid()", "Fantasma"));

    [Fact]
    public Task Same_postal_code_twice_in_a_zone_is_rejected() => AssertRejectedByAsync(
        "ux_zona_entrega_cp", Base + Zona("z", Centro, "Zona") + Cp("z", "37000") + Cp("z", "37000"));

    [Fact]
    public Task Same_colony_ignoring_case_is_rejected() => AssertRejectedByAsync(
        "ux_zona_entrega_cp", Base + Zona("z", Centro, "Zona") + Cp("z", "37020", "Bellavista") + Cp("z", "37020", "BELLAVISTA"));

    [Fact]
    public Task Invalid_postal_code_is_rejected() => AssertRejectedByAsync(
        "ck_zona_entrega_cp_formato", Base + Zona("z", Centro, "Zona") + Cp("z", "3700"));
}
