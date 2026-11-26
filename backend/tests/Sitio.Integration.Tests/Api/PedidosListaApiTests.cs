using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-050: lista de pedidos con filtros, búsqueda y paginación, siempre por la sucursal del usuario (SEC-009).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class PedidosListaApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Admin = "/api/admin";
    private const string Pedidos = $"{Admin}/orders";

    private async Task<Guid> SucursalAsync(string abreviatura)
    {
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var letras = new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]);
        var empresa = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = "P" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), razonSocial = "EMPRESA PEDIDOS", tipoPersona = "moral",
            rfc = letras + FechaHomoclaveRfc(), regimenFiscal = "601", regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        var sucursal = await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa.GetProperty("id").GetGuid()}/sucursales",
            new { abreviatura, nombre = abreviatura + " " + Guid.NewGuid().ToString("N")[..4] }), HttpStatusCode.Created);
        return sucursal.GetProperty("id").GetGuid();
    }

    private async Task<HttpClient> UsuarioAsync(Guid sucursal, string? rol = null)
    {
        var correo = $"p{Guid.NewGuid():N}"[..12] + "@sitio.test";
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: false, sucursalId: sucursal);
        if (rol is not null)
        {
            await ExecCommittedAsync($"UPDATE usuario SET rol_id = md5('rol:{rol}')::uuid WHERE email = '{correo}'");
        }

        var http = ClienteAnonimo(Factory);
        UsarTokenCsrf(http, await http.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin }));
        return http;
    }

    /// <summary>Pedido por SQL con los estados y la fecha de alta indicados. Devuelve id y folio.</summary>
    private async Task<(Guid Id, long Folio)> PedidoAsync(Guid sucursal, string nombre = "Cliente", string telefono = "4771234567",
        string estadoPago = "pendiente", string estadoEntrega = "nuevo", string metodo = "efectivo_mostrador", Guid? zona = null,
        string creado = "now()")
    {
        var id = Guid.NewGuid();
        var pagado = estadoPago is "pagado" or "pagado_tras_vencimiento" or "reembolsado" ? "now()" : "NULL";
        var tipo = zona is null ? "recoger" : "domicilio";
        var direccion = zona is null ? "NULL" : "'{\"calle\":\"Juárez\"}'::jsonb";
        await ExecCommittedAsync(
            "INSERT INTO pedido (id, sucursal_id, cliente_nombre, cliente_telefono, tipo_entrega, zona_entrega_id, direccion_entrega, metodo_pago, " +
            "estado_pago, estado_entrega, requiere_factura, subtotal, envio, total, paid_at, created_at, updated_at, updated_by) " +
            $"VALUES ('{id}', '{sucursal}', '{nombre}', '{telefono}', '{tipo}', {(zona is null ? "NULL" : $"'{zona}'")}, {direccion}, '{metodo}', " +
            $"'{estadoPago}', '{estadoEntrega}', false, 100, 0, 100, {pagado}, {creado}, now(), 'qa');");
        long folio = 0;
        await InRollbackAsync(async sql => folio = await sql.ScalarAsync<long>($"SELECT folio FROM pedido WHERE id = '{id}'"));
        return (id, folio);
    }

    private static Guid[] Ids(JsonElement pagina) =>
        [.. pagina.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid())];

    private async Task<Guid[]> IdsAsync(string url) => Ids(await JsonAsync(await Client.GetAsync(url), HttpStatusCode.OK));

    [Fact]
    public async Task Branch_user_sees_only_own_orders_and_admin_sees_all()
    {
        var centro = await SucursalAsync("CENTRO");
        var norte = await SucursalAsync("NORTE");
        var propio = await PedidoAsync(centro);
        var ajeno = await PedidoAsync(norte);
        using var vendedor = await UsuarioAsync(centro);

        var suyos = await JsonAsync(await vendedor.GetAsync(Pedidos), HttpStatusCode.OK);
        Assert.Equal(1, suyos.GetProperty("total").GetInt32());
        var fila = Assert.Single(suyos.GetProperty("items").EnumerateArray());
        Assert.Equal(propio.Id, fila.GetProperty("id").GetGuid());
        Assert.Equal(centro, fila.GetProperty("sucursalId").GetGuid());
        Assert.Equal(Domain.Tienda.Pedido.Formatear(propio.Folio), fila.GetProperty("folio").GetString());

        // Ni buscando el folio ajeno lo encuentra; pedir otra sucursal es 403.
        var buscado = await JsonAsync(await vendedor.GetAsync($"{Pedidos}?q=F-{ajeno.Folio:D6}"), HttpStatusCode.OK);
        Assert.Equal(0, buscado.GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await vendedor.GetAsync($"{Pedidos}?sucursal={norte}")).StatusCode);

        // El Administrador ve todo y puede filtrar por sucursal.
        Assert.Equal([ajeno.Id], await IdsAsync($"{Pedidos}?sucursal={norte}"));
        var todos = await IdsAsync($"{Pedidos}?tamano=200");
        Assert.Contains(propio.Id, todos);
        Assert.Contains(ajeno.Id, todos);
    }

    [Fact]
    public async Task Stocker_without_orders_permission_gets_403() // el Almacenista no tiene pedidos.ver
    {
        var sucursal = await SucursalAsync("ALM");
        using var almacenista = await UsuarioAsync(sucursal, "almacenista");
        Assert.Equal(HttpStatusCode.Forbidden, (await almacenista.GetAsync(Pedidos)).StatusCode);
    }

    [Fact]
    public async Task Filters_by_payment_and_delivery_state_delivery_type_and_method()
    {
        var sucursal = await SucursalAsync("FILTRO");
        var zona = (await JsonAsync(await PostAsync($"{Admin}/delivery-zones", new
        {
            sucursalId = sucursal, nombre = "Centro", costo = 0, minimoCompra = 0, activa = true, cps = new object[] { new { cp = "37000" } },
        }), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        var pendiente = await PedidoAsync(sucursal);
        var pagado = await PedidoAsync(sucursal, estadoPago: "pagado", estadoEntrega: "entregado", metodo: "tarjeta");
        var domicilio = await PedidoAsync(sucursal, estadoEntrega: "en_camino", metodo: "efectivo_domicilio", zona: zona);
        var url = $"{Pedidos}?sucursal={sucursal}";

        Assert.Equal([pagado.Id], await IdsAsync($"{url}&estadoPago=pagado"));
        Assert.Equal(2, (await IdsAsync($"{url}&estadoPago=pendiente")).Length);
        Assert.Equal([domicilio.Id], await IdsAsync($"{url}&estadoEntrega=en_camino"));
        Assert.Equal([domicilio.Id], await IdsAsync($"{url}&tipoEntrega=domicilio"));
        Assert.Equal([pendiente.Id], await IdsAsync($"{url}&metodo=efectivo_mostrador"));
        Assert.Equal([pagado.Id], await IdsAsync($"{url}&estadoPago=pagado&estadoEntrega=entregado&tipoEntrega=recoger&metodo=tarjeta"));
        Assert.Empty(await IdsAsync($"{url}&estadoPago=pagado&metodo=spei"));

        var json = (await JsonAsync(await Client.GetAsync($"{url}&estadoEntrega=en_camino"), HttpStatusCode.OK)).GetProperty("items")[0];
        Assert.Equal("domicilio", json.GetProperty("tipoEntrega").GetString());
        Assert.Equal("efectivo_domicilio", json.GetProperty("metodoPago").GetString());
        Assert.Equal("pendiente", json.GetProperty("estadoPago").GetString());
        Assert.Equal("en_camino", json.GetProperty("estadoEntrega").GetString());

        await AssertFieldErrorAsync(await Client.GetAsync($"{Pedidos}?estadoPago=aprobado"), "estadoPago");
        await AssertFieldErrorAsync(await Client.GetAsync($"{Pedidos}?estadoEntrega=perdido"), "estadoEntrega");
        await AssertFieldErrorAsync(await Client.GetAsync($"{Pedidos}?tipoEntrega=dron"), "tipoEntrega");
        await AssertFieldErrorAsync(await Client.GetAsync($"{Pedidos}?metodo=cheque"), "metodo");
    }

    [Fact]
    public async Task Search_by_folio_name_or_phone()
    {
        var sucursal = await SucursalAsync("BUSCA");
        var sufijo = Random.Shared.Next(1000, 9999).ToString(CultureInfo.InvariantCulture);
        var jose = await PedidoAsync(sucursal, nombre: $"José Núñez {sufijo}", telefono: "4771112233");
        var ana = await PedidoAsync(sucursal, nombre: $"Ana Ruiz {sufijo}", telefono: "5550009999");
        var url = $"{Pedidos}?sucursal={sucursal}";

        Assert.Equal([jose.Id], await IdsAsync($"{url}&q=F-{jose.Folio:D6}"));
        Assert.Equal([jose.Id], await IdsAsync($"{url}&q=f{jose.Folio:D6}"));
        Assert.Contains(jose.Id, await IdsAsync($"{url}&q={jose.Folio}"));
        Assert.Equal([jose.Id], await IdsAsync($"{url}&q=jose%20nunez"));
        Assert.Equal([jose.Id], await IdsAsync($"{url}&q=477%20111-22"));
        Assert.Equal([ana.Id], await IdsAsync($"{url}&q=0009999"));
        Assert.Equal(2, (await IdsAsync($"{url}&q={sufijo}")).Length);
        Assert.Empty(await IdsAsync($"{url}&q=Pedro%20Inexistente"));
    }

    [Fact]
    public async Task Date_range_is_inclusive_newest_first_and_paginated()
    {
        var sucursal = await SucursalAsync("FECHAS");
        await PedidoAsync(sucursal, creado: "'2024-03-01 10:00-06'");
        var noche = await PedidoAsync(sucursal, creado: "'2024-03-02 23:30-06'"); // ya es 3 de marzo en UTC
        var manana = await PedidoAsync(sucursal, creado: "'2024-03-03 08:00-06'");
        await PedidoAsync(sucursal, creado: "'2024-03-04 00:30-06'");
        var url = $"{Pedidos}?sucursal={sucursal}";

        Assert.Equal([manana.Id, noche.Id], await IdsAsync($"{url}&desde=2024-03-02&hasta=2024-03-03"));
        Assert.Equal([noche.Id], await IdsAsync($"{url}&desde=2024-03-02&hasta=2024-03-02"));
        Assert.Equal(3, (await IdsAsync($"{url}&desde=2024-03-02")).Length);
        Assert.Equal(3, (await IdsAsync($"{url}&hasta=2024-03-03")).Length);

        var pagina = await JsonAsync(await Client.GetAsync($"{url}&desde=2024-03-02&hasta=2024-03-03&pagina=2&tamano=1"), HttpStatusCode.OK);
        Assert.Equal(2, pagina.GetProperty("total").GetInt32());
        Assert.Equal(2, pagina.GetProperty("numeroPagina").GetInt32());
        Assert.Equal([noche.Id], Ids(pagina));

        await AssertFieldErrorAsync(await Client.GetAsync($"{Pedidos}?desde=02/03/2024"), "desde");
        await AssertFieldErrorAsync(await Client.GetAsync($"{Pedidos}?hasta=2024-13-01"), "hasta");
        await AssertFieldErrorAsync(await Client.GetAsync($"{Pedidos}?desde=2024-03-05&hasta=2024-03-01"), "hasta");
    }
}
