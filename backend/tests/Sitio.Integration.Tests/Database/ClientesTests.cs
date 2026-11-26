namespace Sitio.Integration.Tests.Database;

/// <summary>DB-028: cliente, contactos y tipo de venta.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class ClientesTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private const string Contado = "md5('tipo_venta:CONT')::uuid";

    private static string Id(string clave) => $"md5('cliente:{clave}')::uuid";

    private static string Generico(string clave, string telefono) =>
        "INSERT INTO cliente (id, telefono, nombre, es_generico, tipo_venta_id, rfc, razon_social, regimen_fiscal, uso_cfdi, codigo_postal, pais, activo, datos_por_revisar, created_at, updated_at, updated_by) " +
        $"VALUES ({Id(clave)}, '{telefono}', 'Mostrador {clave}', true, {Contado}, 'XAXX010101000', 'PUBLICO EN GENERAL', '616', 'S01', '37000', 'MEX', true, false, now(), now(), 'qa');";

    private static string ConFactura(string clave, string telefono, string rfc = "CMA190214AB3", string tipo = "moral",
        string regimen = "601", string uso = "G03", string razon = "CONSTRUCTORA MARTINEZ") =>
        "INSERT INTO cliente (id, telefono, nombre, es_generico, tipo_venta_id, tipo_persona, rfc, razon_social, regimen_fiscal, uso_cfdi, codigo_postal, pais, activo, datos_por_revisar, created_at, updated_at, updated_by) " +
        $"VALUES ({Id(clave)}, '{telefono}', 'Cliente {clave}', false, {Contado}, '{tipo}', '{rfc}', '{razon}', '{regimen}', '{uso}', '37000', 'MEX', true, false, now(), now(), 'qa');";

    private static string Contacto(string cliente, string? telefono, string? correo = null, bool principal = false, bool facturas = false,
        string estado = "aprobado", bool activo = true) =>
        "INSERT INTO cliente_contacto (id, cliente_id, nombre, telefono, correo, recibe_facturas, es_principal, estado, activo, created_at, updated_at, updated_by) " +
        $"VALUES (gen_random_uuid(), {Id(cliente)}, 'Contacto', {(telefono is null ? "NULL" : $"'{telefono}'")}, {(correo is null ? "NULL" : $"'{correo}'")}, " +
        $"{(facturas ? "true" : "false")}, {(principal ? "true" : "false")}, '{estado}', {(activo ? "true" : "false")}, now(), now(), 'qa');";

    [Fact]
    public Task Sale_types_seed_has_cash_active_and_credit_inactive() => InRollbackAsync(async sql =>
        Assert.Equal("CONT:t:PUE,CRED30:f:PPD", await sql.ScalarAsync<string>(
            "SELECT string_agg(clave || ':' || CASE WHEN activo THEN 't' ELSE 'f' END || ':' || metodo_pago_sat, ',' ORDER BY clave) FROM tipo_venta")));

    [Fact]
    public Task Two_generic_customers_share_the_generic_rfc() => AssertAcceptedAsync(
        Generico("a", "4771111111") + Generico("b", "4772222222"));

    [Fact]
    public Task Customer_with_invoice_data_and_main_contact_is_accepted() => AssertAcceptedAsync(
        ConFactura("c", "4771234567") +
        Contacto("c", "4771234567", principal: true) +
        Contacto("c", "4779876543", "contador@constructora.mx", facturas: true, estado: "pendiente"));

    [Fact]
    public Task Same_real_rfc_twice_is_rejected() => AssertRejectedByAsync("ux_cliente_rfc",
        ConFactura("a", "4771111111") + ConFactura("b", "4772222222"));

    [Fact]
    public Task Same_phone_in_two_customers_is_rejected() => AssertRejectedByAsync("ux_cliente_telefono",
        Generico("a", "4771111111") + Generico("b", "4771111111"));

    [Fact]
    public Task Contact_cannot_use_the_phone_of_another_customer() => AssertRejectedByAsync("ux_telefono_cliente",
        Generico("a", "4771111111") + Generico("b", "4772222222") + Contacto("b", "4771111111"));

    [Fact]
    public Task Customer_cannot_take_a_phone_of_another_customers_contact() => AssertRejectedByAsync("ux_telefono_cliente",
        Generico("a", "4771111111") + Contacto("a", "4773333333") + Generico("b", "4773333333"));

    [Fact]
    public Task Two_active_contacts_with_the_same_phone_are_rejected() => AssertRejectedByAsync("ux_contacto_telefono",
        Generico("a", "4771111111") + Contacto("a", "4773333333") + Contacto("a", "4773333333"));

    [Fact]
    public Task Inactive_contact_frees_its_phone() => AssertAcceptedAsync(
        Generico("a", "4771111111") + Generico("b", "4772222222") + Contacto("a", "4773333333", activo: false) + Contacto("b", "4773333333"));

    [Fact]
    public Task Only_one_main_contact_per_customer() => AssertRejectedByAsync("ux_contacto_principal",
        Generico("a", "4771111111") + Contacto("a", "4771111111", principal: true) + Contacto("a", null, "otro@x.mx", principal: true));

    [Fact]
    public Task Contact_that_receives_invoices_needs_an_email() => AssertRejectedByAsync("ck_contacto_facturas_correo",
        Generico("a", "4771111111") + Contacto("a", "4773333333", facturas: true));

    [Fact]
    public Task Contact_needs_phone_or_email() => AssertRejectedByAsync("ck_contacto_medio",
        Generico("a", "4771111111") + Contacto("a", null));

    [Fact]
    public Task Generic_customer_with_other_fiscal_data_is_rejected() => AssertRejectedByAsync("ck_cliente_generico",
        Generico("a", "4771111111").Replace("'PUBLICO EN GENERAL'", "'JUAN PEREZ'", StringComparison.Ordinal));

    [Fact]
    public Task Invoicing_customer_cannot_use_the_generic_rfc() => AssertRejectedByAsync("ck_cliente_fiscal",
        ConFactura("a", "4771111111", rfc: "XAXX010101000", tipo: "fisica", regimen: "612"));

    [Fact]
    public Task Moral_person_needs_a_12_character_rfc() => AssertRejectedByAsync("ck_cliente_rfc_longitud",
        ConFactura("a", "4771111111", rfc: "PEJU800101AB1"));

    [Fact]
    public Task Regime_must_apply_to_the_person_type() => AssertRejectedByAsync("ck_cliente_regimen_tipo_persona",
        ConFactura("a", "4771111111", rfc: "PEJU800101AB1", tipo: "fisica", regimen: "601"));

    [Fact]
    public Task Phone_must_have_ten_digits() => AssertRejectedByAsync("ck_cliente_telefono", Generico("a", "477123"));
}
