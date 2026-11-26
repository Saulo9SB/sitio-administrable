using static Sitio.Integration.Tests.Database.DatosPrueba;

namespace Sitio.Integration.Tests.Database;

/// <summary>
/// DB-030 líneas y suministro, DB-031 pagos y reembolsos, DB-032 historial, DB-042 reintentar pago
/// y DB-046 índices del admin.
/// </summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class PedidoDetalleTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private static readonly string Pedido = Id("pedido:p");

    private static string ConPedido(string metodo = "efectivo_mostrador", string estadoPago = "pendiente", string expira = "NULL",
        string token = "abcdefghijklmnopqrstuvwxyz0123456789") =>
        Base +
        "INSERT INTO pedido (id, token, sucursal_id, cliente_nombre, cliente_telefono, tipo_entrega, metodo_pago, estado_pago, requiere_factura, " +
        "subtotal, envio, total, expires_at, paid_at, created_at, updated_at, updated_by) " +
        $"VALUES ({Pedido}, '{token}', {Centro}, 'Ana', '4771234567', 'recoger', '{metodo}', '{estadoPago}', false, 20, 0, 20, {expira}, " +
        $"{(estadoPago == "pagado" ? "now()" : "NULL")}, now(), now(), 'vendedor@qa.test');";

    private static string Linea(string precio = "10", string cantidad = "2", string subtotal = "20") =>
        "INSERT INTO linea_pedido (id, pedido_id, producto_id, nombre, sku, unidad, clave_prod_serv, precio_unitario, cantidad, subtotal) " +
        $"VALUES ({Id("linea:1")}, {Pedido}, {Producto(0)}, 'Martillo QA', 'P-000001', 'pza', '27111600', {precio}, {cantidad}, {subtotal});";

    private static string Pago(string clave, string proveedor = "manual", string? id = null) =>
        "INSERT INTO pago (id, pedido_id, metodo, proveedor, proveedor_pago_id, estado, monto, usuario) " +
        $"VALUES ({Id("pago:" + clave)}, {Pedido}, 'tarjeta', '{proveedor}', {(id is null ? "NULL" : $"'{id}'")}, 'aprobado', 20, 'system');";

    // ---------------- DB-030 ----------------

    [Fact]
    public Task Line_with_supply_from_two_warehouses_is_accepted() => AssertAcceptedAsync(ConPedido() + Linea() +
        $"INSERT INTO linea_suministro (id, linea_id, almacen_id, cantidad) VALUES (gen_random_uuid(), {Id("linea:1")}, {A01(Centro)}, 1.5), " +
        $"(gen_random_uuid(), {Id("linea:1")}, {CentroA02}, 0.5);");

    [Fact]
    public Task Line_price_cannot_change_after_ordering() => AssertRejectedByAsync("ck_linea_pedido_inmutable",
        ConPedido() + Linea() + $"UPDATE linea_pedido SET precio_unitario = 1, subtotal = 2 WHERE id = {Id("linea:1")};");

    [Fact]
    public Task Line_subtotal_must_be_price_times_quantity() => AssertRejectedByAsync("ck_linea_pedido_subtotal",
        ConPedido() + Linea(subtotal: "25"));

    [Fact]
    public Task Supply_quantity_must_be_positive() => AssertRejectedByAsync("ck_linea_suministro_cantidad",
        ConPedido() + Linea() + $"INSERT INTO linea_suministro (id, linea_id, almacen_id, cantidad) VALUES (gen_random_uuid(), {Id("linea:1")}, {A01(Centro)}, 0);");

    // ---------------- DB-031 ----------------

    [Fact]
    public Task Same_provider_payment_id_twice_is_rejected() => AssertRejectedByAsync("ux_pago_proveedor_pago_id",
        ConPedido() + Pago("a", "mercado_pago", "MP-123") + Pago("b", "mercado_pago", "MP-123"));

    [Fact]
    public Task Manual_payments_without_provider_id_are_accepted() => AssertAcceptedAsync(
        ConPedido() + Pago("a") + Pago("b") +
        $"INSERT INTO reembolso (id, pago_id, monto, motivo, usuario) VALUES (gen_random_uuid(), {Id("pago:a")}, 5, 'Producto dañado', 'qa');");

    [Fact]
    public Task Mercado_pago_payment_needs_its_id() => AssertRejectedByAsync("ck_pago_mercado_pago_id",
        ConPedido() + Pago("a", "mercado_pago"));

    // ---------------- DB-032 ----------------

    [Fact]
    public Task Every_state_change_is_recorded_with_user_and_reason() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(ConPedido() +
            "SET LOCAL sitio.motivo = 'Cliente avisó que pasa a recoger';" +
            $"UPDATE pedido SET estado_entrega = 'listo_para_recoger', updated_by = 'encargado@qa.test' WHERE id = {Pedido};");
        Assert.Equal(3L, await sql.ScalarAsync<long>($"SELECT count(*) FROM historial_pedido WHERE pedido_id = {Pedido}"));
        Assert.Equal("nuevo>listo_para_recoger|encargado@qa.test|Cliente avisó que pasa a recoger", await sql.ScalarAsync<string>(
            $"SELECT valor_anterior || '>' || valor_nuevo || '|' || usuario || '|' || motivo FROM historial_pedido WHERE pedido_id = {Pedido} AND valor_anterior IS NOT NULL"));
    });

    [Fact]
    public Task Change_without_user_is_recorded_as_system() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(ConPedido() + $"UPDATE pedido SET estado_pago = 'vencido', updated_by = ' ' WHERE id = {Pedido};");
        Assert.Equal("system", await sql.ScalarAsync<string>(
            $"SELECT usuario FROM historial_pedido WHERE pedido_id = {Pedido} AND valor_nuevo = 'vencido'"));
    });

    // ---------------- DB-042 ----------------

    [Fact]
    public Task Pending_card_order_can_be_retried_by_the_public_site() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(ConPedido("tarjeta", expira: "now() + interval '1 hour'") + Linea() +
            "GRANT rol_public TO CURRENT_USER; SET LOCAL ROLE rol_public;");
        Assert.Equal(20m, await sql.ScalarAsync<decimal>("SELECT total FROM fn_reintentar_pago('abcdefghijklmnopqrstuvwxyz0123456789')"));
        Assert.Equal(1, await sql.ScalarAsync<int>("SELECT jsonb_array_length(lineas) FROM fn_reintentar_pago('abcdefghijklmnopqrstuvwxyz0123456789')"));
    });

    [Theory]
    [InlineData("tarjeta", "pagado", "now() + interval '1 hour'")]
    [InlineData("tarjeta", "pendiente", "now() - interval '1 minute'")]
    [InlineData("spei", "pendiente", "now() + interval '1 hour'")]
    public Task Paid_expired_or_non_card_orders_cannot_be_retried(string metodo, string estado, string expira) =>
        AssertRejectedByAsync("pedido_no_reintentable",
            ConPedido(metodo, estado, expira) + "SELECT * FROM fn_reintentar_pago('abcdefghijklmnopqrstuvwxyz0123456789');");

    [Fact]
    public Task Unknown_token_cannot_be_retried() => AssertRejectedByAsync("pedido_no_reintentable",
        "SELECT * FROM fn_reintentar_pago('no-existe-este-token-de-pedido-xxxx');");

    // ---------------- DB-046 ----------------

    [Fact]
    public Task Main_admin_queries_use_indexes_with_ten_thousand_orders() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Base +
            "INSERT INTO pedido (id, sucursal_id, cliente_nombre, cliente_telefono, tipo_entrega, metodo_pago, estado_entrega, requiere_factura, " +
            "subtotal, envio, total, created_at, updated_at, updated_by) " +
            $"SELECT gen_random_uuid(), CASE WHEN g % 2 = 0 THEN {Centro} ELSE {Norte} END, 'Cliente ' || g, lpad(g::text, 10, '4'), 'recoger', " +
            "'efectivo_mostrador', (ARRAY['nuevo','en_preparacion','listo_para_recoger','en_camino','entregado','cancelado'])[g % 6 + 1], false, " +
            "100, 0, 100, now() - g * interval '1 minute', now(), 'qa' FROM generate_series(1, 10000) g;" +
            "ANALYZE pedido;");

        async Task<string> Plan(string consulta) => await sql.ScalarAsync<string>($"EXPLAIN (FORMAT JSON) {consulta}");
        string[] consultas =
        [
            $"SELECT id FROM pedido WHERE sucursal_id = {Centro} ORDER BY created_at DESC LIMIT 50",
            $"SELECT id FROM pedido WHERE sucursal_id = {Centro} AND estado_entrega = 'nuevo' ORDER BY created_at LIMIT 50",
            "SELECT id FROM pedido WHERE cliente_telefono = '4444440123'",
        ];
        foreach (var c in consultas)
        {
            var plan = await Plan(c);
            Assert.DoesNotContain("\"Seq Scan\"", plan, StringComparison.Ordinal);
            Assert.Contains("ix_pedido_", plan, StringComparison.Ordinal);
        }

        // Productos: con pocos renglones el planificador prefiere leer todo; se comprueba que el
        // índice trigram sirve para LIKE '%…%' (búsqueda sin acentos, SKU y código de barras).
        await sql.ExecAsync("SET LOCAL enable_seqscan = off;");
        Assert.Contains("ix_producto_nombre_trgm", await Plan("SELECT id FROM producto WHERE normalizar_nombre(nombre) LIKE '%martil%'"), StringComparison.Ordinal);
        Assert.Contains("ix_producto_sku_trgm", await Plan("SELECT id FROM producto WHERE sku LIKE '%00012%'"), StringComparison.Ordinal);
    });
}
