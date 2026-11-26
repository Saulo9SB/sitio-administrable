using System.Net;
using System.Text.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-009, API-012, API-021, API-027, API-030, API-048 y API-067.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class EmpresasContenidoApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private static string LetrasAleatorias(int n) => new([.. Enumerable.Range(0, n).Select(_ => (char)('A' + Random.Shared.Next(26)))]);

    private const string Admin = "/api/admin";

    private static string Rfc(int longitud)
    {
        var letras = LetrasAleatorias(longitud - 9);
        return letras + FechaHomoclaveRfc();
    }

    private static string Abrev() => "E" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

    private async Task<Guid> RegimenSaDeCvAsync() =>
        (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK))
        .EnumerateArray().First(r => r.GetProperty("abreviatura").GetString() == "S.A. de C.V.").GetProperty("id").GetGuid();

    private async Task<JsonElement> CrearEmpresaAsync(string? rfc = null) => await JsonAsync(await PostAsync($"{Admin}/empresas", new
    {
        abreviatura = Abrev(),
        razonSocial = "ferreteria el tornillo",
        tipoPersona = "moral",
        rfc = (rfc ?? Rfc(12)).ToLowerInvariant(),
        regimenFiscal = "601",
        regimenCapitalId = await RegimenSaDeCvAsync(),
        usoCfdi = "G03",
        codigoPostalFiscal = "37000",
    }), HttpStatusCode.Created);

    // ---- API-009 ----

    [Fact]
    public async Task Company_is_saved_in_uppercase()
    {
        var empresa = await CrearEmpresaAsync();
        Assert.Equal("FERRETERIA EL TORNILLO", empresa.GetProperty("razonSocial").GetString());
        Assert.Equal(empresa.GetProperty("rfc").GetString(), empresa.GetProperty("rfc").GetString()!.ToUpperInvariant());
    }

    [Fact]
    public async Task Duplicate_rfc_returns_409()
    {
        var rfc = Rfc(12);
        await CrearEmpresaAsync(rfc);
        await AssertConflictAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = Abrev(), razonSocial = "OTRA", tipoPersona = "moral", rfc, regimenFiscal = "601",
            regimenCapitalId = await RegimenSaDeCvAsync(), usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), "rfc_duplicado");
    }

    [Fact]
    public async Task Regime_for_individuals_returns_400_on_regimenFiscal() => await AssertFieldErrorAsync(await PostAsync($"{Admin}/empresas", new
    {
        abreviatura = Abrev(), razonSocial = "EMPRESA", tipoPersona = "moral", rfc = Rfc(12), regimenFiscal = "612",
        regimenCapitalId = await RegimenSaDeCvAsync(), usoCfdi = "G03", codigoPostalFiscal = "37000",
    }), "regimenFiscal");

    [Fact]
    public async Task Rfc_length_must_match_person_type() => await AssertFieldErrorAsync(await PostAsync($"{Admin}/empresas", new
    {
        abreviatura = Abrev(), razonSocial = "JUAN PEREZ", tipoPersona = "fisica", rfc = Rfc(12), regimenFiscal = "612",
        usoCfdi = "G03", codigoPostalFiscal = "37000",
    }), "rfc");

    [Fact]
    public async Task Individual_drops_the_capital_regime()
    {
        var empresa = await CrearEmpresaAsync();
        var id = empresa.GetProperty("id").GetGuid();
        var json = await JsonAsync(await PutAsync($"{Admin}/empresas/{id}", new
        {
            abreviatura = empresa.GetProperty("abreviatura").GetString(), razonSocial = "JUAN PEREZ GOMEZ", tipoPersona = "fisica",
            rfc = Rfc(13), regimenFiscal = "612", regimenCapitalId = await RegimenSaDeCvAsync(), usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.OK);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("regimenCapitalId").ValueKind);
    }

    // ---- API-012 ----

    [Fact]
    public async Task Creating_a_branch_returns_it_with_its_A01()
    {
        var empresa = (await CrearEmpresaAsync()).GetProperty("id").GetGuid();
        var sucursal = await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa}/sucursales", new
        {
            abreviatura = "centro", nombre = "Sucursal Centro", telefono = "477 123 4567", codigoPostal = "37000",
        }), HttpStatusCode.Created);

        Assert.Equal("CENTRO", sucursal.GetProperty("abreviatura").GetString());
        Assert.Equal("4771234567", sucursal.GetProperty("telefono").GetString());
        var a01 = Assert.Single(sucursal.GetProperty("almacenes").EnumerateArray());
        Assert.Equal("A01", a01.GetProperty("codigo").GetString());
        Assert.True(a01.GetProperty("esPrincipal").GetBoolean());
    }

    [Fact]
    public async Task Branch_in_inactive_company_returns_409()
    {
        var empresa = (await CrearEmpresaAsync()).GetProperty("id").GetGuid();
        await ExecCommittedAsync($"UPDATE empresa SET activa = false WHERE id = '{empresa}'");
        await AssertConflictAsync(await PostAsync($"{Admin}/empresas/{empresa}/sucursales", new { abreviatura = "NORTE", nombre = "Norte" }), "empresa_inactiva");
    }

    [Fact]
    public async Task Duplicate_branch_abbreviation_returns_409()
    {
        var empresa = (await CrearEmpresaAsync()).GetProperty("id").GetGuid();
        await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa}/sucursales", new { abreviatura = "SUR", nombre = "Sur" }), HttpStatusCode.Created);
        await AssertConflictAsync(await PostAsync($"{Admin}/empresas/{empresa}/sucursales", new { abreviatura = "SUR", nombre = "Sur dos" }), "sucursal_duplicada");
    }

    [Fact]
    public async Task Manager_cannot_be_assigned_until_users_exist() => await AssertFieldErrorAsync(
        await PostAsync($"{Admin}/empresas/{Guid.NewGuid()}/sucursales", new { abreviatura = "X", nombre = "X", encargadoId = Guid.NewGuid() }),
        "encargadoId");

    // ---- API-021 ----

    [Fact]
    public async Task Visible_section_without_images_is_saved_hidden_with_a_notice()
    {
        var json = await JsonAsync(await PostAsync($"{Admin}/sections", new { title = "Nuestras flores", isVisible = true }), HttpStatusCode.Created);

        Assert.False(json.GetProperty("isVisible").GetBoolean());
        Assert.Equal("grid", json.GetProperty("layout").GetString());
        Assert.Contains("seccion_oculta_sin_imagenes", json.GetProperty("avisos").EnumerateArray().Select(a => a.GetString()));
    }

    [Fact]
    public async Task Sections_are_created_at_the_end_and_listed_with_image_count()
    {
        var a = await JsonAsync(await PostAsync($"{Admin}/sections", new { title = Unico("A"), layout = "carousel" }), HttpStatusCode.Created);
        var b = await JsonAsync(await PostAsync($"{Admin}/sections", new { title = Unico("B") }), HttpStatusCode.Created);
        Assert.Equal(a.GetProperty("sortOrder").GetInt32() + 1, b.GetProperty("sortOrder").GetInt32());

        var lista = await JsonAsync(await Client.GetAsync($"{Admin}/sections"), HttpStatusCode.OK);
        var item = lista.EnumerateArray().Single(s => s.GetProperty("id").GetGuid() == a.GetProperty("id").GetGuid());
        Assert.Equal(0, item.GetProperty("imageCount").GetInt32());
        Assert.Equal("carousel", item.GetProperty("layout").GetString());
    }

    [Fact]
    public async Task Section_with_an_image_can_be_visible()
    {
        var seccion = await JsonAsync(await PostAsync($"{Admin}/sections", new { title = Unico("Galería") }), HttpStatusCode.Created);
        var id = seccion.GetProperty("id").GetGuid();
        await ExecCommittedAsync(
            "INSERT INTO section_image (id, section_id, image_key, alt_text, sort_order, width, height, created_at, updated_at, updated_by) " +
            $"VALUES (md5(random()::text)::uuid, '{id}', 'home/x.webp', 'Ramo de rosas rojas', 1, 800, 600, now(), now(), 'prueba')");

        var json = await JsonAsync(await PutAsync($"{Admin}/sections/{id}", new { title = "Galería", isVisible = true }), HttpStatusCode.OK);
        Assert.True(json.GetProperty("isVisible").GetBoolean());
        Assert.Single(json.GetProperty("images").EnumerateArray());
    }

    [Fact]
    public async Task Unknown_layout_returns_400() =>
        await AssertFieldErrorAsync(await PostAsync($"{Admin}/sections", new { layout = "mosaico" }), "layout");

    // ---- API-027 ----

    [Fact]
    public async Task Social_links_warn_on_domain_mismatch_reject_duplicates_and_reorder()
    {
        await ExecCommittedAsync("DELETE FROM social_link");

        var ig = await JsonAsync(await PostAsync($"{Admin}/footer/social-links", new { network = "instagram", url = "https://facebook.com/petalos" }), HttpStatusCode.Created);
        Assert.Contains("dominio_no_coincide", ig.GetProperty("avisos").EnumerateArray().Select(a => a.GetString()));

        await AssertConflictAsync(await PostAsync($"{Admin}/footer/social-links", new { network = "instagram", url = "https://instagram.com/otra" }), "red_duplicada");

        var fb = await JsonAsync(await PostAsync($"{Admin}/footer/social-links", new { network = "facebook", url = "https://www.facebook.com/petalos" }), HttpStatusCode.Created);
        Assert.Empty(fb.GetProperty("avisos").EnumerateArray());

        var orden = await JsonAsync(await PutAsync($"{Admin}/footer/social-links/order", new { ids = new[] { fb.GetProperty("id").GetGuid(), ig.GetProperty("id").GetGuid() } }), HttpStatusCode.OK);
        Assert.Equal(["facebook", "instagram"], orden.EnumerateArray().Select(l => l.GetProperty("network").GetString()));

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"{Admin}/footer/social-links/{fb.GetProperty("id").GetGuid()}")).StatusCode);
        var lista = await JsonAsync(await Client.GetAsync($"{Admin}/footer/social-links"), HttpStatusCode.OK);
        Assert.Equal(1, Assert.Single(lista.EnumerateArray()).GetProperty("sortOrder").GetInt32());
    }

    [Fact]
    public async Task Other_network_needs_a_label() =>
        await AssertFieldErrorAsync(await PostAsync($"{Admin}/footer/social-links", new { network = "otra", url = "https://petalos.mx" }), "label");

    [Fact]
    public async Task Http_url_returns_400() =>
        await AssertFieldErrorAsync(await PostAsync($"{Admin}/footer/social-links", new { network = "tiktok", url = "http://tiktok.com/@x" }), "url");

    // ---- API-030 ----

    [Fact]
    public async Task Category_with_published_products_cannot_be_deactivated()
    {
        var categoria = await JsonAsync(await PostAsync($"{Admin}/categories", new { nombre = Unico("Ramos"), mostrarEnMenu = true }), HttpStatusCode.Created);
        var id = categoria.GetProperty("id").GetGuid();
        var slug = $"p-{Guid.NewGuid():N}";
        await ExecCommittedAsync(
            "BEGIN;" +
            "INSERT INTO producto (id,nombre,slug,estado,precio,clave_prod_serv,unidad_medida_id,objeto_impuesto,tasa_iva,vender_en_linea,created_at,updated_at,updated_by) " +
            $"VALUES (md5('{slug}')::uuid,'Prod {slug}','{slug}','publicado',10,'27111600',(SELECT id FROM unidad_medida WHERE clave='PZA'),'02',0.16,true,now(),now(),'prueba');" +
            $"INSERT INTO producto_categoria (producto_id,categoria_id,es_principal) VALUES (md5('{slug}')::uuid, '{id}', true);" +
            "COMMIT;");

        await AssertConflictAsync(await PatchAsync($"{Admin}/categories/{id}/estado", new { activo = false }), "categoria_con_productos");
    }

    [Fact]
    public async Task Deactivating_a_category_removes_it_from_the_menu()
    {
        var categoria = await JsonAsync(await PostAsync($"{Admin}/categories", new { nombre = Unico("Temporada"), mostrarEnMenu = true }), HttpStatusCode.Created);
        Assert.True(categoria.GetProperty("mostrarEnMenu").GetBoolean());

        var json = await JsonAsync(await PatchAsync($"{Admin}/categories/{categoria.GetProperty("id").GetGuid()}/estado", new { activo = false }), HttpStatusCode.OK);
        Assert.False(json.GetProperty("activa").GetBoolean());
        Assert.False(json.GetProperty("mostrarEnMenu").GetBoolean());
    }

    [Fact]
    public async Task Duplicate_category_name_returns_409()
    {
        var nombre = Unico("Chocolates");
        await JsonAsync(await PostAsync($"{Admin}/categories", new { nombre }), HttpStatusCode.Created);
        await AssertConflictAsync(await PostAsync($"{Admin}/categories", new { nombre = nombre.ToUpperInvariant(), slug = $"x-{Guid.NewGuid():N}" }), "categoria_duplicada");
    }

    [Fact]
    public async Task Rate_with_not_taxable_object_returns_400() => await AssertFieldErrorAsync(
        await PostAsync($"{Admin}/categories", new { nombre = Unico("Exentos"), objetoImpuestoSugerido = "01", tasaIvaSugerida = 0.16 }),
        "tasaIvaSugerida");

    // ---- API-048 ----

    [Fact]
    public async Task Payment_methods_keep_at_least_one_active_and_spei_needs_data()
    {
        await ExecCommittedAsync(
            "UPDATE store_settings SET spei_banco = NULL, spei_titular = NULL, spei_clabe = NULL;" +
            "UPDATE metodo_pago SET activo = (clave = 'efectivo_mostrador');");

        await AssertConflictAsync(await PutAsync($"{Admin}/payment-methods/efectivo_mostrador", new { activo = false }), "ultimo_metodo_activo");
        await AssertConflictAsync(await PutAsync($"{Admin}/payment-methods/spei", new { activo = true }), "spei_sin_datos");

        var tarjeta = await JsonAsync(await PutAsync($"{Admin}/payment-methods/tarjeta", new { activo = true, vencimientoMinutos = 45 }), HttpStatusCode.OK);
        Assert.Equal(45, tarjeta.GetProperty("vencimientoMinutos").GetInt32());
        await AssertFieldErrorAsync(await PutAsync($"{Admin}/payment-methods/efectivo_domicilio", new { activo = true, vencimientoMinutos = 60 }), "vencimientoMinutos");
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync($"{Admin}/payment-methods/bitcoin", new { activo = true })).StatusCode);
    }

    // ---- API-067 ----

    [Fact]
    public async Task Audit_is_paginated_and_filtered()
    {
        var marca = await JsonAsync(await PostAsync($"{Admin}/marcas", new { nombre = Unico("Auditada") }), HttpStatusCode.Created);
        var id = marca.GetProperty("id").GetGuid();
        await PatchAsync($"{Admin}/marcas/{id}/estado", new { activo = false });

        var pagina = await JsonAsync(await Client.GetAsync($"{Admin}/audit?entidad=marca&id={id}&tamano=1"), HttpStatusCode.OK);

        Assert.Equal(2, pagina.GetProperty("total").GetInt32());
        Assert.Equal("desactivacion", Assert.Single(pagina.GetProperty("items").EnumerateArray()).GetProperty("accion").GetString());
    }
}
