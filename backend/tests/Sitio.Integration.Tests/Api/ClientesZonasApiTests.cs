using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-066 tipos de venta, API-060 clientes, API-049 zonas de entrega y API-008 catálogos SAT y CP.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class ClientesZonasApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Admin = "/api/admin";

    private async Task<Guid> SucursalAsync(string abreviatura)
    {
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var letras = new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]);
        var empresa = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = "Z" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), razonSocial = "EMPRESA ZONAS", tipoPersona = "moral",
            rfc = letras + FechaHomoclaveRfc(), regimenFiscal = "601", regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        var sucursal = await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa.GetProperty("id").GetGuid()}/sucursales",
            new { abreviatura, nombre = abreviatura + " " + Guid.NewGuid().ToString("N")[..4] }), HttpStatusCode.Created);
        return sucursal.GetProperty("id").GetGuid();
    }

    private async Task<HttpClient> UsuarioAsync(Guid sucursal, string? rol = null, params string[] permisos)
    {
        var correo = $"u{Guid.NewGuid():N}"[..12] + "@sitio.test";
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: false, sucursalId: sucursal);
        if (permisos.Length > 0)
        {
            var nuevo = await JsonAsync(await PostAsync($"{Admin}/roles", new { nombre = Unico("Rol prueba"), permisos }), HttpStatusCode.Created);
            await ExecCommittedAsync($"UPDATE usuario SET rol_id = '{nuevo.GetProperty("id").GetGuid()}' WHERE email = '{correo}'");
        }
        else if (rol is not null)
        {
            await ExecCommittedAsync($"UPDATE usuario SET rol_id = md5('rol:{rol}')::uuid WHERE email = '{correo}'");
        }

        var http = ClienteAnonimo(Factory);
        UsarTokenCsrf(http, await http.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin }));
        return http;
    }

    // ---------------- API-066 ----------------

    [Fact]
    public async Task Sale_types_cash_is_default_and_credit_cannot_be_enabled_in_v1()
    {
        var tipos = await JsonAsync(await Client.GetAsync($"{Admin}/sale-types"), HttpStatusCode.OK);
        var contado = tipos.EnumerateArray().Single(t => t.GetProperty("clave").GetString() == "CONT");
        var credito = tipos.EnumerateArray().Single(t => t.GetProperty("clave").GetString() == "CRED30");
        Assert.True(contado.GetProperty("porOmision").GetBoolean());
        Assert.True(contado.GetProperty("activo").GetBoolean());
        Assert.False(credito.GetProperty("activo").GetBoolean());

        await AssertConflictAsync(await Client.PutAsJsonAsync($"{Admin}/sale-types/{credito.GetProperty("id").GetGuid()}",
            new { nombre = "Crédito 30 días", activo = true }), "credito_no_habilitado");
        await AssertConflictAsync(await Client.PutAsJsonAsync($"{Admin}/sale-types/{contado.GetProperty("id").GetGuid()}",
            new { nombre = "Contado", activo = false }), "tipo_venta_por_omision");
    }

    // ---------------- API-060 ----------------

    [Fact]
    public async Task Customers_are_searched_by_phone_name_business_name_or_rfc()
    {
        var sufijo = Random.Shared.Next(1000, 9999).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var telefono = "55" + Random.Shared.Next(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var rfc = new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]) + FechaHomoclaveRfc();
        var razon = $"CONSTRUCTORA ÁLAMOS {sufijo}";
        await ExecCommittedAsync(
            "INSERT INTO cliente (id, telefono, nombre, es_generico, tipo_venta_id, tipo_persona, rfc, razon_social, regimen_fiscal, uso_cfdi, codigo_postal, pais, activo, datos_por_revisar, created_at, updated_at, updated_by) " +
            $"VALUES (gen_random_uuid(), '{telefono}', 'José Núñez {sufijo}', false, md5('tipo_venta:CONT')::uuid, 'moral', '{rfc}', '{razon}', '601', 'G03', '37000', 'MEX', true, false, now(), now(), 'qa')");

        async Task<int> Total(string consulta) =>
            (await JsonAsync(await Client.GetAsync($"{Admin}/customers?{consulta}"), HttpStatusCode.OK)).GetProperty("total").GetInt32();

        Assert.Equal(1, await Total($"q={Uri.EscapeDataString(telefono[..3] + " " + telefono[3..])}"));
        Assert.Equal(1, await Total($"q={Uri.EscapeDataString($"jose nunez {sufijo}")}"));
        Assert.Equal(1, await Total($"q={Uri.EscapeDataString($"alamos {sufijo}")}"));
        Assert.Equal(1, await Total($"q={rfc.ToLowerInvariant()}"));
        Assert.Equal(1, await Total($"q={rfc}&generico=false&tipoVenta=cont&estatus=activo"));
        Assert.Equal(0, await Total($"q={rfc}&generico=true"));

        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync($"{Admin}/customers?estatus=borrado")).StatusCode);
    }

    [Fact]
    public async Task Customers_without_permission_is_403()
    {
        using var almacenista = await UsuarioAsync(await SucursalAsync("SINCLI"), rol: "almacenista");
        Assert.Equal(HttpStatusCode.Forbidden, (await almacenista.GetAsync($"{Admin}/customers")).StatusCode);
    }

    // ---------------- API-049 ----------------

    [Fact]
    public async Task Admin_creates_a_zone_for_a_branch_and_unknown_postal_code_is_400()
    {
        var sucursal = await SucursalAsync("ZONAS");
        var zona = await JsonAsync(await PostAsync($"{Admin}/delivery-zones", new
        {
            sucursalId = sucursal, nombre = "Centro", costo = 45, minimoCompra = 300, activa = true,
            cps = new object[] { new { cp = "37000" }, new { cp = "37020", colonia = "Bellavista" } },
        }), HttpStatusCode.Created);
        Assert.Equal(sucursal, zona.GetProperty("sucursalId").GetGuid());
        Assert.Equal(2, zona.GetProperty("cps").GetArrayLength());

        var editada = await JsonAsync(await Client.PutAsJsonAsync($"{Admin}/delivery-zones/{zona.GetProperty("id").GetGuid()}", new
        {
            nombre = "Centro", costo = 0, minimoCompra = 0, activa = true, cps = new object[] { new { cp = "37150" } },
        }), HttpStatusCode.OK);
        Assert.Equal("37150", editada.GetProperty("cps")[0].GetProperty("cp").GetString());

        await AssertFieldErrorAsync(await PostAsync($"{Admin}/delivery-zones", new
        {
            sucursalId = sucursal, nombre = "Lejos", costo = 10, minimoCompra = 0, activa = true, cps = new object[] { new { cp = "99999" } },
        }), "cps");
        await AssertFieldErrorAsync(await PostAsync($"{Admin}/delivery-zones", new
        {
            sucursalId = sucursal, nombre = "Negativa", costo = -1, minimoCompra = 0, activa = true, cps = new object[] { new { cp = "37000" } },
        }), "costo");
        await AssertConflictAsync(await PostAsync($"{Admin}/delivery-zones", new
        {
            sucursalId = sucursal, nombre = "Centro", costo = 1, minimoCompra = 0, activa = true, cps = new object[] { new { cp = "37000" } },
        }), "zona_duplicada");
    }

    [Fact]
    public async Task Branch_user_only_sees_and_edits_zones_of_their_branch()
    {
        var propia = await SucursalAsync("PROPIA");
        var ajena = await SucursalAsync("AJENA");
        var deAjena = await JsonAsync(await PostAsync($"{Admin}/delivery-zones", new
        {
            sucursalId = ajena, nombre = "Ajena", costo = 1, minimoCompra = 0, activa = true, cps = new object[] { new { cp = "37000" } },
        }), HttpStatusCode.Created);

        using var encargado = await UsuarioAsync(propia, null, "configuracion.ver", "configuracion.editar");
        var creada = await JsonAsync(await encargado.PostAsJsonAsync($"{Admin}/delivery-zones", new
        {
            nombre = "Mía", costo = 20, minimoCompra = 0, activa = true, cps = new object[] { new { cp = "37000" } },
        }), HttpStatusCode.Created);
        Assert.Equal(propia, creada.GetProperty("sucursalId").GetGuid());

        var lista = await JsonAsync(await encargado.GetAsync($"{Admin}/delivery-zones?sucursal={ajena}"), HttpStatusCode.OK);
        Assert.All(lista.EnumerateArray(), z => Assert.Equal(propia, z.GetProperty("sucursalId").GetGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, (await encargado.PostAsJsonAsync($"{Admin}/delivery-zones", new
        {
            sucursalId = ajena, nombre = "Intrusa", costo = 1, minimoCompra = 0, activa = true, cps = new object[] { new { cp = "37000" } },
        })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await encargado.PutAsJsonAsync($"{Admin}/delivery-zones/{deAjena.GetProperty("id").GetGuid()}", new
        {
            nombre = "Robada", costo = 1, minimoCompra = 0, activa = true, cps = new object[] { new { cp = "37000" } },
        })).StatusCode);
    }

    // ---------------- API-008 ----------------

    [Fact]
    public async Task Sat_and_postal_code_lookups_need_only_a_session()
    {
        using var almacenista = await UsuarioAsync(await SucursalAsync("CATSAT"), rol: "almacenista");

        var prod = await JsonAsync(await almacenista.GetAsync($"{Admin}/catalogos/sat/prod-serv?q=electrico"), HttpStatusCode.OK);
        Assert.Contains(prod.EnumerateArray(), p => p.GetProperty("clave").GetString() == "26121500");
        var unidades = await JsonAsync(await almacenista.GetAsync($"{Admin}/catalogos/sat/unidades?q=kil"), HttpStatusCode.OK);
        Assert.Contains(unidades.EnumerateArray(), u => u.GetProperty("clave").GetString() == "KGM");
        Assert.True(unidades.GetArrayLength() <= 20);

        Assert.Equal(HttpStatusCode.BadRequest, (await almacenista.GetAsync($"{Admin}/catalogos/sat/prod-serv?q=a")).StatusCode);

        var cp = await JsonAsync(await almacenista.GetAsync($"{Admin}/catalogos/cp/37000"), HttpStatusCode.OK);
        Assert.Equal("Guanajuato", cp.GetProperty("estado").GetString());
        Assert.Equal(2, cp.GetProperty("colonias").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await almacenista.GetAsync($"{Admin}/catalogos/cp/99999")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await almacenista.GetAsync($"{Admin}/catalogos/cp/3700")).StatusCode);

        var usos = await JsonAsync(await almacenista.GetAsync($"{Admin}/catalogos/sat/uso-cfdi?regimen=616"), HttpStatusCode.OK);
        Assert.Contains(usos.EnumerateArray(), u => u.GetProperty("clave").GetString() == "S01");
    }

    // ---------------- API-061 ----------------

    private static string Telefono() => "33" + Random.Shared.Next(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string RfcMoral() => new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]) + FechaHomoclaveRfc();

    private static object ConFactura(string telefono, string rfc, string uso = "G03") => new
    {
        telefono, nombre = "Constructora Martínez", esGenerico = false, tipoPersona = "moral", rfc, razonSocial = "constructora martinez",
        regimenFiscal = "601", usoCfdi = uso, calle = "Av. Hidalgo", noExterior = "1520", colonia = "Barrio Arriba", ciudad = "León",
        estado = "Guanajuato", codigoPostal = "37000",
    };

    [Fact]
    public async Task Generic_customer_gets_fixed_fiscal_data_and_a_main_contact()
    {
        var telefono = Telefono();
        var c = await JsonAsync(await PostAsync($"{Admin}/customers", new
        {
            telefono = $"+52 {telefono[..3]} {telefono[3..6]}-{telefono[6..]}", nombre = "Mostrador", esGenerico = true,
            rfc = "IGNORADO", regimenFiscal = "601",
        }), HttpStatusCode.Created);
        Assert.Equal(telefono, c.GetProperty("telefono").GetString());
        Assert.Equal("XAXX010101000", c.GetProperty("rfc").GetString());
        Assert.Equal("616", c.GetProperty("regimenFiscal").GetString());
        var principal = Assert.Single(c.GetProperty("contactos").EnumerateArray());
        Assert.True(principal.GetProperty("esPrincipal").GetBoolean());
        Assert.Equal(telefono, principal.GetProperty("telefono").GetString());
    }

    [Fact]
    public async Task Invoicing_customer_needs_complete_and_compatible_fiscal_data()
    {
        var incompleto = await PostAsync($"{Admin}/customers", new { telefono = Telefono(), nombre = "Sin datos", esGenerico = false });
        Assert.Equal(HttpStatusCode.BadRequest, incompleto.StatusCode);
        var errores = (await incompleto.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        foreach (var campo in new[] { "tipoPersona", "rfc", "razonSocial", "codigoPostal", "calle", "noExterior", "colonia" })
        {
            Assert.True(errores.TryGetProperty(campo, out _), campo);
        }

        await AssertFieldErrorAsync(await PostAsync($"{Admin}/customers", ConFactura(Telefono(), RfcMoral(), uso: "D01")), "usoCfdi");

        var rfc = RfcMoral();
        var creado = await JsonAsync(await PostAsync($"{Admin}/customers", ConFactura(Telefono(), rfc)), HttpStatusCode.Created);
        Assert.Equal("CONSTRUCTORA MARTINEZ", creado.GetProperty("razonSocial").GetString());
        await AssertConflictAsync(await PostAsync($"{Admin}/customers", ConFactura(Telefono(), rfc)), "rfc_duplicado");
        await AssertConflictAsync(await PostAsync($"{Admin}/customers", ConFactura(creado.GetProperty("telefono").GetString()!, RfcMoral())),
            "telefono_duplicado");
    }

    [Fact]
    public async Task Editing_the_phone_updates_the_main_contact_and_inactive_sale_type_is_rejected()
    {
        var c = await JsonAsync(await PostAsync($"{Admin}/customers", new { telefono = Telefono(), nombre = "Cliente edición", esGenerico = true }),
            HttpStatusCode.Created);
        var nuevo = Telefono();
        var editado = await JsonAsync(await Client.PutAsJsonAsync($"{Admin}/customers/{c.GetProperty("id").GetGuid()}",
            new { telefono = nuevo, nombre = "Cliente edición", esGenerico = true }), HttpStatusCode.OK);
        Assert.Equal(nuevo, editado.GetProperty("contactos")[0].GetProperty("telefono").GetString());

        var credito = (await JsonAsync(await Client.GetAsync($"{Admin}/sale-types"), HttpStatusCode.OK)).EnumerateArray()
            .Single(t => t.GetProperty("clave").GetString() == "CRED30").GetProperty("id").GetGuid();
        await AssertFieldErrorAsync(await PostAsync($"{Admin}/customers", new
        {
            telefono = Telefono(), nombre = "A crédito", esGenerico = true, tipoVentaId = credito,
        }), "tipoVentaId");
    }

    // ---------------- API-062 / API-063 ----------------

    private async Task<JsonElement> ClienteGenericoAsync() =>
        await JsonAsync(await PostAsync($"{Admin}/customers", new { telefono = Telefono(), nombre = "Cliente contactos", esGenerico = true }),
            HttpStatusCode.Created);

    [Fact]
    public async Task Customer_is_deactivated_activated_and_fiscal_data_confirmed()
    {
        var id = (await ClienteGenericoAsync()).GetProperty("id").GetGuid();
        Assert.False((await JsonAsync(await PostAsync($"{Admin}/customers/{id}/deactivate", new { }), HttpStatusCode.OK)).GetProperty("activo").GetBoolean());
        Assert.True((await JsonAsync(await PostAsync($"{Admin}/customers/{id}/activate", new { }), HttpStatusCode.OK)).GetProperty("activo").GetBoolean());

        // Uno capturado desde la web, con factura pero sin domicilio: no se puede confirmar.
        var web = Guid.NewGuid();
        await ExecCommittedAsync(
            "INSERT INTO cliente (id, telefono, nombre, es_generico, tipo_venta_id, tipo_persona, rfc, razon_social, regimen_fiscal, uso_cfdi, codigo_postal, pais, activo, datos_por_revisar, created_at, updated_at, updated_by) " +
            $"VALUES ('{web}', '{Telefono()}', 'Desde la web', false, md5('tipo_venta:CONT')::uuid, 'moral', '{RfcMoral()}', 'WEB SA', '601', 'G03', '37000', 'MEX', true, true, now(), now(), 'web')");
        await AssertConflictAsync(await PostAsync($"{Admin}/customers/{web}/confirm-fiscal", new { }), "datos_fiscales_incompletos");
        await ExecCommittedAsync($"UPDATE cliente SET calle = 'Hidalgo', no_exterior = '1', colonia = 'Centro', ciudad = 'León', estado = 'Guanajuato' WHERE id = '{web}'");
        var confirmado = await JsonAsync(await PostAsync($"{Admin}/customers/{web}/confirm-fiscal", new { }), HttpStatusCode.OK);
        Assert.False(confirmado.GetProperty("datosPorRevisar").GetBoolean());
    }

    [Fact]
    public async Task Contacts_keep_one_main_require_email_for_invoices_and_unique_phones()
    {
        var cliente = await ClienteGenericoAsync();
        var id = cliente.GetProperty("id").GetGuid();
        var ruta = $"{Admin}/customers/{id}/contacts";

        await AssertFieldErrorAsync(await PostAsync(ruta, new { nombre = "Contador", telefono = Telefono(), recibeFacturas = true }), "correo");
        await AssertConflictAsync(await PostAsync(ruta, new { nombre = "Duplicado", telefono = cliente.GetProperty("telefono").GetString() }),
            "telefono_en_uso");

        var nuevoTel = Telefono();
        var lista = await JsonAsync(await PostAsync(ruta, new { nombre = "Residente", telefono = nuevoTel, correo = "Obra@Constructora.MX", recibeFacturas = true, esPrincipal = true }),
            HttpStatusCode.Created);
        var principales = lista.EnumerateArray().Where(k => k.GetProperty("esPrincipal").GetBoolean()).ToList();
        var principal = Assert.Single(principales);
        Assert.Equal(nuevoTel, principal.GetProperty("telefono").GetString());
        Assert.Equal("obra@constructora.mx", principal.GetProperty("correo").GetString());
        var detalle = await JsonAsync(await Client.GetAsync($"{Admin}/customers/{id}"), HttpStatusCode.OK);
        Assert.Equal(nuevoTel, detalle.GetProperty("telefono").GetString());

        var anterior = lista.EnumerateArray().Single(k => !k.GetProperty("esPrincipal").GetBoolean()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"{ruta}/{anterior}")).StatusCode);
        await AssertConflictAsync(await Client.DeleteAsync($"{ruta}/{principal.GetProperty("id").GetGuid()}"), "contacto_principal");
    }
}
