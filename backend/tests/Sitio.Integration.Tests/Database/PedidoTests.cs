using static Sitio.Integration.Tests.Database.DatosPrueba;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-029: pedido con folio, token y estados independientes de pago y entrega (D-21).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class PedidoTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private static string Pedido(string clave, string metodo = "efectivo_mostrador", string tipo = "recoger", string estadoPago = "pendiente",
        string? paidAt = null, string subtotal = "100", string envio = "0", string total = "100", string extra = "", string valores = "") =>
        "INSERT INTO pedido (id, sucursal_id, cliente_nombre, cliente_telefono, tipo_entrega, metodo_pago, estado_pago, requiere_factura, " +
        $"subtotal, envio, total, paid_at, created_at, updated_at, updated_by{extra}) " +
        $"VALUES ({Id("pedido:" + clave)}, {Centro}, 'Ana', '4771234567', '{tipo}', '{metodo}', '{estadoPago}', false, " +
        $"{subtotal}, {envio}, {total}, {paidAt ?? "NULL"}, now(), now(), 'qa'{valores});";

    [Fact]
    public Task Order_gets_consecutive_folio_and_a_random_url_safe_token() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Base + Pedido("a") + Pedido("b"));
        Assert.Matches("^F-[0-9]{6}$", Domain.Tienda.Pedido.Formatear(await sql.ScalarAsync<long>($"SELECT folio FROM pedido WHERE id = {Id("pedido:a")}")));
        Assert.Equal(1L, await sql.ScalarAsync<long>(
            $"SELECT (SELECT folio FROM pedido WHERE id = {Id("pedido:b")}) - (SELECT folio FROM pedido WHERE id = {Id("pedido:a")})"));
        var token = await sql.ScalarAsync<string>($"SELECT token FROM pedido WHERE id = {Id("pedido:a")}");
        Assert.Matches("^[A-Za-z0-9_-]{32}$", token);
        Assert.NotEqual(token, await sql.ScalarAsync<string>($"SELECT token FROM pedido WHERE id = {Id("pedido:b")}"));
        Assert.Equal("nuevo", await sql.ScalarAsync<string>($"SELECT estado_entrega FROM pedido WHERE id = {Id("pedido:a")}"));
    });

    [Fact]
    public Task Approved_is_not_a_payment_state() => AssertRejectedByAsync("ck_pedido_estado_pago",
        Base + Pedido("a", estadoPago: "aprobado"));

    [Fact]
    public Task Paid_after_expiration_is_a_valid_state() => AssertAcceptedAsync(
        Base + Pedido("a", estadoPago: "pagado_tras_vencimiento", paidAt: "now()"));

    [Fact]
    public Task Paid_order_needs_paid_at() => AssertRejectedByAsync("ck_pedido_pagado",
        Base + Pedido("a", estadoPago: "pagado"));

    [Fact]
    public Task Duplicate_token_is_rejected() => AssertRejectedByAsync("ux_pedido_token",
        Base + Pedido("a", extra: ", token", valores: ", 'abcdefghijklmnopqrstuvwxyz012345'")
             + Pedido("b", extra: ", token", valores: ", 'abcdefghijklmnopqrstuvwxyz012345'"));

    [Fact]
    public Task Short_token_is_rejected() => AssertRejectedByAsync("ck_pedido_token",
        Base + Pedido("a", extra: ", token", valores: ", 'corto'"));

    [Fact]
    public Task Home_delivery_needs_zone_and_address() => AssertRejectedByAsync("ck_pedido_domicilio",
        Base + Pedido("a", tipo: "domicilio"));

    [Fact]
    public Task Cash_on_delivery_only_for_home_delivery() => AssertRejectedByAsync("ck_pedido_efectivo_domicilio",
        Base + Pedido("a", metodo: "efectivo_domicilio"));

    [Fact]
    public Task Total_must_be_subtotal_plus_shipping() => AssertRejectedByAsync("ck_pedido_importes",
        Base + Pedido("a", subtotal: "100", envio: "50", total: "120"));

}
