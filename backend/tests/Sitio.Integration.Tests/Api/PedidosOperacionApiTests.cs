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
}
