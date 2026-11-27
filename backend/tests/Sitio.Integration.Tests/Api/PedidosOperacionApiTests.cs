using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-051 a API-059: detalle, cambios, resumen y acciones sobre pedidos (pago manual, entrega, entregar y cobrar, cancelar).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class PedidosOperacionApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Admin = "/api/admin";
    private const string Pedidos = $"{Admin}/orders";

    private async Task<Guid> SucursalAsync(string abreviatura)
    {
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var letras = new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]);
        var empresa = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = "O" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), razonSocial = "EMPRESA OPERACION", tipoPersona = "moral",
            rfc = letras + FechaHomoclaveRfc(), regimenFiscal = "601", regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        var sucursal = await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa.GetProperty("id").GetGuid()}/sucursales",
            new { abreviatura, nombre = abreviatura + " " + Guid.NewGuid().ToString("N")[..4] }), HttpStatusCode.Created);
        return sucursal.GetProperty("id").GetGuid();
    }

    /// <summary>Usuario de sucursal con rol Vendedor (pedidos.ver y pedidos.gestionar, sin pedidos.marcar_pagado).</summary>
    private async Task<HttpClient> VendedorAsync(Guid sucursal)
    {
        var correo = $"o{Guid.NewGuid():N}"[..12] + "@sitio.test";
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: false, sucursalId: sucursal);
        var http = ClienteAnonimo(Factory);
        UsarTokenCsrf(http, await http.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin }));
        return http;
    }

    private async Task<Guid> ZonaAsync(Guid sucursal) =>
        (await JsonAsync(await PostAsync($"{Admin}/delivery-zones", new
        {
            sucursalId = sucursal, nombre = Unico("Zona"), costo = 0, minimoCompra = 0, activa = true, cps = new object[] { new { cp = "37000" } },
        }), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private async Task<Guid> PedidoAsync(Guid sucursal, string estadoPago = "pendiente", string estadoEntrega = "nuevo",
        string metodo = "efectivo_mostrador", Guid? zona = null, string creado = "now()", decimal total = 100)
    {
        var id = Guid.NewGuid();
        var pagado = estadoPago is "pagado" or "pagado_tras_vencimiento" or "reembolsado" ? "now()" : "NULL";
        var tipo = zona is null ? "recoger" : "domicilio";
        var direccion = zona is null ? "NULL" : "'{\"calle\":\"Juárez\",\"colonia\":\"Centro\",\"cp\":\"37000\"}'::jsonb";
        var monto = total.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await ExecCommittedAsync(
            "INSERT INTO pedido (id, sucursal_id, cliente_nombre, cliente_telefono, tipo_entrega, zona_entrega_id, direccion_entrega, metodo_pago, " +
            "estado_pago, estado_entrega, requiere_factura, subtotal, envio, total, paid_at, created_at, updated_at, updated_by) " +
            $"VALUES ('{id}', '{sucursal}', 'Cliente Operación', '4771234567', '{tipo}', {(zona is null ? "NULL" : $"'{zona}'")}, {direccion}, '{metodo}', " +
            $"'{estadoPago}', '{estadoEntrega}', false, {monto}, 0, {monto}, {pagado}, {creado}, now(), 'qa');");
        return id;
    }

    private Task<HttpResponseMessage> EntregaAsync(Guid id, string estado, string? motivo = null, HttpClient? http = null) =>
        (http ?? Client).PutAsJsonAsync($"{Pedidos}/{id}/fulfillment", new { estado, motivo });

    private static string Texto(JsonElement json, string propiedad) => json.GetProperty(propiedad).GetString()!;

    [Fact]
    public async Task Detail_shows_order_and_hides_other_branches()
    {
        var centro = await SucursalAsync("DCEN");
        var norte = await SucursalAsync("DNOR");
        var propio = await PedidoAsync(centro);
        var ajeno = await PedidoAsync(norte);
        using var vendedor = await VendedorAsync(centro);

        var detalle = await JsonAsync(await vendedor.GetAsync($"{Pedidos}/{propio}"), HttpStatusCode.OK);
        Assert.Equal(propio, detalle.GetProperty("id").GetGuid());
        Assert.Equal("Cliente Operación", Texto(detalle.GetProperty("cliente"), "nombre"));
        Assert.Equal("recoger", Texto(detalle, "tipoEntrega"));
        Assert.Equal("efectivo_mostrador", Texto(detalle, "metodoPago"));
        Assert.Equal("sin_reserva", Texto(detalle, "reserva"));
        Assert.False(detalle.GetProperty("reembolsoPendiente").GetBoolean());
        Assert.Empty(detalle.GetProperty("pagos").EnumerateArray());

        Assert.Equal(HttpStatusCode.NotFound, (await vendedor.GetAsync($"{Pedidos}/{ajeno}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"{Pedidos}/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Manual_payment_marks_the_order_paid_once()
    {
        var sucursal = await SucursalAsync("PAGO");
        var pedido = await PedidoAsync(sucursal, metodo: "spei");

        await AssertFieldErrorAsync(await PostAsync($"{Pedidos}/{pedido}/payments", new { fecha = "2099-01-01T00:00:00Z" }), "fecha");
        await AssertFieldErrorAsync(await PostAsync($"{Pedidos}/{pedido}/payments", new { referencia = new string('x', 101) }), "referencia");

        var pagado = await JsonAsync(await PostAsync($"{Pedidos}/{pedido}/payments", new { referencia = "SPEI 123" }), HttpStatusCode.OK);
        Assert.Equal("pagado", Texto(pagado, "estadoPago"));
        Assert.NotEqual(JsonValueKind.Null, pagado.GetProperty("paidAt").ValueKind);
        var pago = Assert.Single(pagado.GetProperty("pagos").EnumerateArray());
        Assert.Equal("manual", Texto(pago, "proveedor"));
        Assert.Equal("spei", Texto(pago, "metodo"));
        Assert.Equal("SPEI 123", Texto(pago, "referencia"));
        Assert.Equal(100m, pago.GetProperty("monto").GetDecimal());
        Assert.Contains(pagado.GetProperty("historial").EnumerateArray(), h => Texto(h, "valorNuevo") == "pagado");

        await AssertConflictAsync(await PostAsync($"{Pedidos}/{pedido}/payments", new { }), "pedido_ya_pagado");

        var tarjeta = await PedidoAsync(sucursal, metodo: "tarjeta");
        await AssertConflictAsync(await PostAsync($"{Pedidos}/{tarjeta}/payments", new { }), "pago_tarjeta");
    }

    [Fact]
    public async Task Seller_without_mark_paid_permission_cannot_register_payments()
    {
        var sucursal = await SucursalAsync("SINPAG");
        var pedido = await PedidoAsync(sucursal);
        using var vendedor = await VendedorAsync(sucursal);

        Assert.Equal(HttpStatusCode.Forbidden, (await vendedor.PostAsJsonAsync($"{Pedidos}/{pedido}/payments", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await vendedor.PostAsJsonAsync($"{Pedidos}/{pedido}/deliver-and-pay", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await EntregaAsync(pedido, "entregado", "Excepción", vendedor)).StatusCode);
    }

    [Fact]
    public async Task Fulfillment_follows_the_state_machine()
    {
        var sucursal = await SucursalAsync("ENTR");
        var pedido = await PedidoAsync(sucursal, estadoPago: "pagado", metodo: "tarjeta");

        await AssertFieldErrorAsync(await EntregaAsync(pedido, "volando"), "estado");
        await AssertConflictAsync(await EntregaAsync(pedido, "entregado"), "transicion_invalida");
        await AssertConflictAsync(await EntregaAsync(pedido, "cancelado"), "transicion_invalida");
        Assert.Equal("en_preparacion", Texto(await JsonAsync(await EntregaAsync(pedido, "en_preparacion"), HttpStatusCode.OK), "estadoEntrega"));
        await AssertConflictAsync(await EntregaAsync(pedido, "en_camino"), "transicion_invalida"); // es para recoger
        await JsonAsync(await EntregaAsync(pedido, "listo_para_recoger"), HttpStatusCode.OK);
        var entregado = await JsonAsync(await EntregaAsync(pedido, "entregado"), HttpStatusCode.OK);
        Assert.Equal("entregado", Texto(entregado, "estadoEntrega"));
        // Alta + tres cambios.
        Assert.Equal(4, entregado.GetProperty("historial").EnumerateArray().Count(h => Texto(h, "campo") == "estado_entrega"));
        await AssertConflictAsync(await EntregaAsync(pedido, "en_preparacion"), "ESTADO_FINAL");
    }

    [Fact]
    public async Task Delivering_unpaid_needs_a_reason()
    {
        var sucursal = await SucursalAsync("EXCP");
        var pedido = await PedidoAsync(sucursal, estadoEntrega: "listo_para_recoger");

        await AssertConflictAsync(await EntregaAsync(pedido, "entregado"), "pago_pendiente");
        var entregado = await JsonAsync(await EntregaAsync(pedido, "entregado", "Cliente frecuente, paga el lunes"), HttpStatusCode.OK);
        Assert.Equal("entregado", Texto(entregado, "estadoEntrega"));
        Assert.Equal("pendiente", Texto(entregado, "estadoPago"));
        Assert.Contains(entregado.GetProperty("historial").EnumerateArray(),
            h => h.GetProperty("motivo").ValueKind == JsonValueKind.String && Texto(h, "motivo") == "Cliente frecuente, paga el lunes");
    }

    [Fact]
    public async Task Deliver_and_pay_is_atomic_and_only_for_cash_on_delivery()
    {
        var sucursal = await SucursalAsync("DOMI");
        var zona = await ZonaAsync(sucursal);
        var pedido = await PedidoAsync(sucursal, estadoEntrega: "en_camino", metodo: "efectivo_domicilio", zona: zona);

        var listo = await JsonAsync(await PostAsync($"{Pedidos}/{pedido}/deliver-and-pay", new { }), HttpStatusCode.OK);
        Assert.Equal("pagado", Texto(listo, "estadoPago"));
        Assert.Equal("entregado", Texto(listo, "estadoEntrega"));
        Assert.Equal("efectivo_domicilio", Texto(Assert.Single(listo.GetProperty("pagos").EnumerateArray()), "metodo"));
        await AssertConflictAsync(await PostAsync($"{Pedidos}/{pedido}/deliver-and-pay", new { }), "pedido_ya_pagado");

        // Si la entrega no procede, tampoco queda pagado.
        var preparando = await PedidoAsync(sucursal, estadoEntrega: "en_preparacion", metodo: "efectivo_domicilio", zona: zona);
        await AssertConflictAsync(await PostAsync($"{Pedidos}/{preparando}/deliver-and-pay", new { }), "transicion_invalida");
        Assert.Equal("pendiente", Texto(await JsonAsync(await Client.GetAsync($"{Pedidos}/{preparando}"), HttpStatusCode.OK), "estadoPago"));

        var mostrador = await PedidoAsync(sucursal);
        await AssertConflictAsync(await PostAsync($"{Pedidos}/{mostrador}/deliver-and-pay", new { }), "metodo_no_aplica");
    }

    [Fact]
    public async Task Cancel_requires_reason_and_is_final()
    {
        var sucursal = await SucursalAsync("CANC");
        var pedido = await PedidoAsync(sucursal);

        await AssertFieldErrorAsync(await PostAsync($"{Pedidos}/{pedido}/cancel", new { }), "motivo");
        await AssertFieldErrorAsync(await PostAsync($"{Pedidos}/{pedido}/cancel", new { motivo = new string('x', 201) }), "motivo");
        var cancelado = await JsonAsync(await PostAsync($"{Pedidos}/{pedido}/cancel", new { motivo = "El cliente ya no lo quiere" }), HttpStatusCode.OK);
        Assert.Equal("cancelado", Texto(cancelado, "estadoEntrega"));
        Assert.False(cancelado.GetProperty("reembolsoPendiente").GetBoolean());
        Assert.Contains(cancelado.GetProperty("historial").EnumerateArray(),
            h => h.GetProperty("motivo").ValueKind == JsonValueKind.String && Texto(h, "motivo") == "El cliente ya no lo quiere");
        await AssertConflictAsync(await PostAsync($"{Pedidos}/{pedido}/cancel", new { motivo = "Otra vez" }), "pedido_cancelado");
        await AssertConflictAsync(await PostAsync($"{Pedidos}/{pedido}/payments", new { }), "pedido_cancelado");

        var pagado = await PedidoAsync(sucursal, estadoPago: "pagado", metodo: "tarjeta");
        Assert.True((await JsonAsync(await PostAsync($"{Pedidos}/{pagado}/cancel", new { motivo = "Sin existencias" }), HttpStatusCode.OK))
            .GetProperty("reembolsoPendiente").GetBoolean());

        var entregado = await PedidoAsync(sucursal, estadoPago: "pagado", estadoEntrega: "entregado", metodo: "tarjeta");
        await AssertConflictAsync(await PostAsync($"{Pedidos}/{entregado}/cancel", new { motivo = "Tarde" }), "ESTADO_FINAL");
    }

    [Fact]
    public async Task Changes_return_orders_updated_after_the_mark()
    {
        var sucursal = await SucursalAsync("CAMB");
        var desde = DateTime.UtcNow.AddMinutes(-1).ToString("O");
        var pedido = await PedidoAsync(sucursal);

        await AssertFieldErrorAsync(await Client.GetAsync($"{Pedidos}/changes"), "since");
        await AssertFieldErrorAsync(await Client.GetAsync($"{Pedidos}/changes?since=ayer"), "since");

        var cambios = await JsonAsync(await Client.GetAsync($"{Pedidos}/changes?since={Uri.EscapeDataString(desde)}"), HttpStatusCode.OK);
        Assert.Contains(cambios.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == pedido);
        Assert.Equal(JsonValueKind.String, cambios.GetProperty("marca").ValueKind);

        var futuro = await JsonAsync(await Client.GetAsync($"{Pedidos}/changes?since=2099-01-01T00:00:00Z"), HttpStatusCode.OK);
        Assert.Empty(futuro.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Summary_counts_the_day_without_cancelled_orders()
    {
        var sucursal = await SucursalAsync("RESU");
        const string dia = "'2024-05-10 10:00-06'";
        await PedidoAsync(sucursal, creado: dia, total: 150);
        await PedidoAsync(sucursal, estadoPago: "pagado", estadoEntrega: "entregado", metodo: "tarjeta", creado: dia, total: 200);
        await PedidoAsync(sucursal, estadoEntrega: "cancelado", creado: dia, total: 999);
        await PedidoAsync(sucursal, creado: "'2024-05-11 10:00-06'");

        var resumen = await JsonAsync(await Client.GetAsync($"{Pedidos}/summary?fecha=2024-05-10&sucursal={sucursal}"), HttpStatusCode.OK);
        Assert.Equal(3, resumen.GetProperty("pedidos").GetInt32());
        Assert.Equal(1, resumen.GetProperty("cancelados").GetInt32());
        Assert.Equal(350m, resumen.GetProperty("total").GetDecimal());
        Assert.Equal(200m, resumen.GetProperty("cobrado").GetDecimal());
        Assert.Equal(1, resumen.GetProperty("pendientesPago").GetInt32());
        Assert.Equal(1, resumen.GetProperty("pendientesEntrega").GetInt32());
        Assert.Equal(2, resumen.GetProperty("porMetodo").GetArrayLength());

        await AssertFieldErrorAsync(await Client.GetAsync($"{Pedidos}/summary?fecha=10/05/2024"), "fecha");
    }

    private Task PagoAsync(Guid pedido, decimal monto, string metodo = "tarjeta") =>
        ExecCommittedAsync(
            "INSERT INTO pago (id, pedido_id, metodo, proveedor, proveedor_pago_id, estado, monto, usuario, created_at) " +
            $"VALUES (gen_random_uuid(), '{pedido}', '{metodo}', 'mercado_pago', '{Guid.NewGuid():N}', 'aprobado', " +
            $"{monto.ToString(System.Globalization.CultureInfo.InvariantCulture)}, 'publico', now());");

    /// <summary>Producto con <paramref name="stock"/> piezas en el A01 de la sucursal.</summary>
    private async Task<Guid> ProductoAsync(Guid sucursal, decimal stock)
    {
        var slug = $"ped-{Guid.NewGuid():N}";
        await ExecCommittedAsync(
            "INSERT INTO producto (id,nombre,slug,estado,unidad_medida_id,vender_en_linea,created_at,updated_at,updated_by) " +
            $"VALUES (md5('{slug}')::uuid,'Prod {slug}','{slug}','borrador',(SELECT id FROM unidad_medida WHERE clave='PZA'),false,now(),now(),'qa');" +
            $"SELECT fn_aplicar_movimiento(md5('{slug}')::uuid, {A01(sucursal)}, 'entrada', {stock}, NULL, 'qa');");
        Guid id = default;
        await InRollbackAsync(async sql => id = await sql.ScalarAsync<Guid>($"SELECT md5('{slug}')::uuid"));
        return id;
    }

    private static string A01(Guid sucursal) => $"(SELECT id FROM almacen WHERE sucursal_id = '{sucursal}' AND codigo = 'A01')";

    /// <summary>Línea del pedido apartada en el A01 y, según el caso, liberada (venció) o convertida en venta.</summary>
    private Task LineaAsync(Guid sucursal, Guid pedido, Guid producto, int cantidad, string despues)
    {
        var linea = Guid.NewGuid();
        var sql =
            "INSERT INTO linea_pedido (id,pedido_id,producto_id,nombre,sku,unidad,precio_unitario,cantidad,subtotal) " +
            $"VALUES ('{linea}','{pedido}','{producto}','Cable','SKU-QA','pza',50,{cantidad},{cantidad * 50});" +
            $"INSERT INTO linea_suministro (id,linea_id,almacen_id,cantidad) VALUES (gen_random_uuid(),'{linea}',{A01(sucursal)},{cantidad});" +
            $"SELECT fn_aplicar_movimiento('{producto}', {A01(sucursal)}, 'reserva', {cantidad}, NULL, 'qa', '{pedido}');";
        if (despues != "reservada")
        {
            sql += $"SELECT fn_aplicar_movimiento('{producto}', {A01(sucursal)}, '{despues}', {cantidad}, NULL, 'qa', '{pedido}');";
        }

        return ExecCommittedAsync(sql);
    }

    private async Task<(decimal Stock, decimal Reservado)> ExistenciaAsync(Guid sucursal, Guid producto)
    {
        decimal stock = 0, reservado = 0;
        await InRollbackAsync(async sql =>
        {
            stock = await sql.ScalarAsync<decimal>($"SELECT stock FROM existencia WHERE producto_id = '{producto}' AND almacen_id = {A01(sucursal)}");
            reservado = await sql.ScalarAsync<decimal>($"SELECT reservado FROM existencia WHERE producto_id = '{producto}' AND almacen_id = {A01(sucursal)}");
        });
        return (stock, reservado);
    }

    [Fact]
    public async Task Refund_is_partial_or_total_and_never_exceeds_what_was_paid()
    {
        var sucursal = await SucursalAsync("REEM");
        var pedido = await PedidoAsync(sucursal, estadoPago: "pagado", metodo: "tarjeta");
        await PagoAsync(pedido, 100);
        var ruta = $"{Pedidos}/{pedido}/refund";

        await AssertFieldErrorAsync(await PostAsync(ruta, new { monto = 10 }), "motivo");
        await AssertFieldErrorAsync(await PostAsync(ruta, new { monto = 0, motivo = "Ajuste" }), "monto");
        await AssertFieldErrorAsync(await PostAsync(ruta, new { monto = 1.005m, motivo = "Ajuste" }), "monto");
        await AssertFieldErrorAsync(await PostAsync(ruta, new { motivo = "Ajuste", referencia = new string('x', 101) }), "referencia");

        var parcial = await JsonAsync(await PostAsync(ruta, new { monto = 30, motivo = "Faltó una pieza" }), HttpStatusCode.OK);
        Assert.Equal("pagado", Texto(parcial, "estadoPago"));
        var reembolso = Assert.Single(Assert.Single(parcial.GetProperty("pagos").EnumerateArray()).GetProperty("reembolsos").EnumerateArray());
        Assert.Equal(30m, reembolso.GetProperty("monto").GetDecimal());

        await AssertConflictAsync(await PostAsync(ruta, new { monto = 71, motivo = "Ajuste" }), "monto_excede");
        await AssertConflictAsync(await PostAsync(ruta, new { motivo = "Todo" }), "cancelar_primero");

        await JsonAsync(await PostAsync($"{Pedidos}/{pedido}/cancel", new { motivo = "Sin existencias" }), HttpStatusCode.OK);
        var total = await JsonAsync(await PostAsync(ruta, new { motivo = "Cancelado por la tienda", referencia = $"MP-{pedido:N}" }), HttpStatusCode.OK);
        Assert.Equal("reembolsado", Texto(total, "estadoPago"));
        Assert.False(total.GetProperty("reembolsoPendiente").GetBoolean());
        Assert.Contains(total.GetProperty("historial").EnumerateArray(),
            h => Texto(h, "valorNuevo") == "reembolsado" && Texto(h, "motivo") == "Cancelado por la tienda");
        await AssertConflictAsync(await PostAsync(ruta, new { monto = 1, motivo = "Otra vez" }), "pedido_no_pagado");

        var otro = await PedidoAsync(sucursal, estadoPago: "pagado", estadoEntrega: "cancelado", metodo: "tarjeta");
        await PagoAsync(otro, 100);
        await AssertConflictAsync(await PostAsync($"{Pedidos}/{otro}/refund", new { motivo = "Dup", referencia = $"MP-{pedido:N}" }), "reembolso_duplicado");

        var pendiente = await PedidoAsync(sucursal);
        await AssertConflictAsync(await PostAsync($"{Pedidos}/{pendiente}/refund", new { motivo = "Nada" }), "pedido_no_pagado");
    }

    [Fact]
    public async Task Seller_cannot_refund_or_attend_late_payments()
    {
        var sucursal = await SucursalAsync("SINREE");
        var pedido = await PedidoAsync(sucursal, estadoPago: "pagado_tras_vencimiento", metodo: "tarjeta");
        using var vendedor = await VendedorAsync(sucursal);

        Assert.Equal(HttpStatusCode.Forbidden, (await vendedor.PostAsJsonAsync($"{Pedidos}/{pedido}/refund", new { motivo = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await vendedor.PostAsJsonAsync($"{Pedidos}/{pedido}/late-payment", new { decision = "surtir" })).StatusCode);
    }

    [Fact]
    public async Task Late_payment_can_be_fulfilled_when_there_is_stock()
    {
        var sucursal = await SucursalAsync("TARD");
        var producto = await ProductoAsync(sucursal, 5);
        var pedido = await PedidoAsync(sucursal, estadoPago: "pagado_tras_vencimiento", metodo: "tarjeta");
        await LineaAsync(sucursal, pedido, producto, 2, "liberacion");
        var ruta = $"{Pedidos}/{pedido}/late-payment";

        await AssertFieldErrorAsync(await PostAsync(ruta, new { decision = "esperar" }), "decision");
        var surtido = await JsonAsync(await PostAsync(ruta, new { decision = "surtir" }), HttpStatusCode.OK);
        Assert.Equal("pagado", Texto(surtido, "estadoPago"));
        Assert.Equal("convertida", Texto(surtido, "reserva"));
        Assert.Contains(surtido.GetProperty("historial").EnumerateArray(),
            h => Texto(h, "valorAnterior") == "pagado_tras_vencimiento" && Texto(h, "valorNuevo") == "pagado");
        Assert.Equal((3m, 0m), await ExistenciaAsync(sucursal, producto));
        await AssertConflictAsync(await PostAsync(ruta, new { decision = "surtir" }), "no_es_pago_tardio");

        // Sin disponible: 409 y nada se mueve.
        var grande = await PedidoAsync(sucursal, estadoPago: "pagado_tras_vencimiento", metodo: "tarjeta");
        await LineaAsync(sucursal, grande, producto, 3, "liberacion");
        await ExecCommittedAsync($"SELECT fn_aplicar_movimiento('{producto}', {A01(sucursal)}, 'ajuste', -1, 'Merma', 'qa')");
        await AssertConflictAsync(await PostAsync($"{Pedidos}/{grande}/late-payment", new { decision = "surtir" }), "STOCK_INSUFICIENTE");
        Assert.Equal((2m, 0m), await ExistenciaAsync(sucursal, producto));
        Assert.Equal("pagado_tras_vencimiento",
            Texto(await JsonAsync(await Client.GetAsync($"{Pedidos}/{grande}"), HttpStatusCode.OK), "estadoPago"));
    }

    [Fact]
    public async Task Late_payment_refund_cancels_returns_stock_and_refunds_everything()
    {
        var sucursal = await SucursalAsync("TREE");
        var producto = await ProductoAsync(sucursal, 5);
        var pedido = await PedidoAsync(sucursal, estadoPago: "pagado_tras_vencimiento", metodo: "tarjeta");
        await LineaAsync(sucursal, pedido, producto, 2, "entrega");
        await PagoAsync(pedido, 100);
        Assert.Equal((3m, 0m), await ExistenciaAsync(sucursal, producto));
        var ruta = $"{Pedidos}/{pedido}/late-payment";

        await AssertFieldErrorAsync(await PostAsync(ruta, new { decision = "reembolsar" }), "motivo");
        var listo = await JsonAsync(await PostAsync(ruta, new { decision = "reembolsar", motivo = "El cliente ya compró en otro lado" }),
            HttpStatusCode.OK);
        Assert.Equal("cancelado", Texto(listo, "estadoEntrega"));
        Assert.Equal("reembolsado", Texto(listo, "estadoPago"));
        Assert.Equal("devuelta", Texto(listo, "reserva"));
        Assert.Equal((5m, 0m), await ExistenciaAsync(sucursal, producto));

        var normal = await PedidoAsync(sucursal, estadoPago: "pagado", metodo: "tarjeta");
        await AssertConflictAsync(await PostAsync($"{Pedidos}/{normal}/late-payment", new { decision = "surtir" }), "no_es_pago_tardio");
    }

    [Fact]
    public async Task Cancelling_a_paid_order_returns_the_sold_stock()
    {
        var sucursal = await SucursalAsync("CDEV");
        var producto = await ProductoAsync(sucursal, 4);
        var pedido = await PedidoAsync(sucursal, estadoPago: "pagado", metodo: "tarjeta");
        await LineaAsync(sucursal, pedido, producto, 3, "entrega");

        var cancelado = await JsonAsync(await PostAsync($"{Pedidos}/{pedido}/cancel", new { motivo = "Sin entrega posible" }), HttpStatusCode.OK);
        Assert.Equal("devuelta", Texto(cancelado, "reserva"));
        Assert.True(cancelado.GetProperty("reembolsoPendiente").GetBoolean());
        Assert.Equal((4m, 0m), await ExistenciaAsync(sucursal, producto));
    }

    [Fact]
    public async Task Order_customer_can_be_changed_and_customer_lists_its_orders()
    {
        var centro = await SucursalAsync("CLIP");
        var norte = await SucursalAsync("CLIN");
        var pedido = await PedidoAsync(centro);
        var ajeno = await PedidoAsync(norte);
        var telefono = () => "477" + Random.Shared.Next(1_000_000, 9_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var cliente = (await JsonAsync(await PostAsync($"{Admin}/customers", new { telefono = telefono(), nombre = "Mostrador Centro", esGenerico = true }),
            HttpStatusCode.Created)).GetProperty("id").GetGuid();
        var inactivo = (await JsonAsync(await PostAsync($"{Admin}/customers", new { telefono = telefono(), nombre = "Baja", esGenerico = true }),
            HttpStatusCode.Created)).GetProperty("id").GetGuid();
        await PostAsync($"{Admin}/customers/{inactivo}/deactivate", new { });
        var ruta = $"{Pedidos}/{pedido}/customer";

        await AssertFieldErrorAsync(await Client.PutAsJsonAsync(ruta, new { }), "clienteId");
        await AssertFieldErrorAsync(await Client.PutAsJsonAsync(ruta, new { clienteId = Guid.NewGuid() }), "clienteId");
        await AssertConflictAsync(await Client.PutAsJsonAsync(ruta, new { clienteId = inactivo }), "cliente_inactivo");

        var cambiado = await JsonAsync(await Client.PutAsJsonAsync(ruta, new { clienteId = cliente, motivo = "Es cliente frecuente" }), HttpStatusCode.OK);
        Assert.Equal(cliente, cambiado.GetProperty("cliente").GetProperty("id").GetGuid());
        Assert.Contains(cambiado.GetProperty("historial").EnumerateArray(),
            h => Texto(h, "campo") == "cliente" && Texto(h, "valorNuevo") == "Mostrador Centro" && Texto(h, "motivo") == "Es cliente frecuente");
        await JsonAsync(await Client.PutAsJsonAsync($"{Pedidos}/{ajeno}/customer", new { clienteId = cliente }), HttpStatusCode.OK);

        var todos = await JsonAsync(await Client.GetAsync($"{Admin}/customers/{cliente}/orders"), HttpStatusCode.OK);
        Assert.Equal(2, todos.GetProperty("total").GetInt32());
        using var vendedor = await VendedorAsync(centro);
        var propios = await JsonAsync(await vendedor.GetAsync($"{Admin}/customers/{cliente}/orders"), HttpStatusCode.OK);
        Assert.Equal(pedido, Assert.Single(propios.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"{Admin}/customers/{Guid.NewGuid()}/orders")).StatusCode);
    }
}
