using System.Net;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-019 (Home), API-026 (footer), API-068 (tema), API-047 (tienda) y API-002 (bitácora).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class ContenidoYConfiguracionApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Admin = "/api/admin";

    // ---- API-019 ----

    [Fact]
    public async Task Home_update_trims_and_returns_who_and_when()
    {
        var json = await JsonAsync(
            await PutAsync($"{Admin}/home", new { title = "  Florería Pétalos ", objective = "Flores frescas para toda ocasión." }),
            HttpStatusCode.OK);

        Assert.Equal("Florería Pétalos", json.GetProperty("title").GetString());
        Assert.Equal(CorreoAdmin, json.GetProperty("modificado").GetProperty("updatedBy").GetString());

        var leido = await JsonAsync(await Client.GetAsync($"{Admin}/home"), HttpStatusCode.OK);
        Assert.Equal("Florería Pétalos", leido.GetProperty("title").GetString());
    }

    [Theory]
    [InlineData("ab", "Flores frescas para toda ocasión.", "title")]
    [InlineData("   ", "Flores frescas para toda ocasión.", "title")]
    [InlineData("Florería", "Corto", "objective")]
    public async Task Home_with_invalid_lengths_returns_400_on_the_field(string title, string objective, string campo) =>
        await AssertFieldErrorAsync(await PutAsync($"{Admin}/home", new { title, objective }), campo);

    // ---- API-026 ----

    [Fact]
    public async Task Footer_normalizes_phone_and_whatsapp_and_blanks()
    {
        var json = await JsonAsync(await PutAsync($"{Admin}/footer", new
        {
            tagline = "  ",
            phone = "(477) 123-4567",
            email = "hola@petalos.mx",
            whatsappNumber = "+52 477 123 4567",
            whatsappMessage = "Hola, quiero un ramo",
            mapsUrl = "https://maps.app.goo.gl/abc",
        }), HttpStatusCode.OK);

        Assert.Equal("4771234567", json.GetProperty("phone").GetString());
        Assert.Equal("524771234567", json.GetProperty("whatsappNumber").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, json.GetProperty("tagline").ValueKind);
    }

    [Theory]
    [InlineData("phone", "477-123-45")]
    [InlineData("email", "no-es-correo")]
    [InlineData("mapsUrl", "http://maps.google.com")]
    [InlineData("whatsappNumber", "4771234567")]
    public async Task Footer_invalid_field_returns_400_on_that_field(string campo, string valor) =>
        await AssertFieldErrorAsync(await PutAsync($"{Admin}/footer", new Dictionary<string, string> { [campo] = valor }), campo);

    [Fact]
    public async Task Whatsapp_message_without_number_is_rejected() =>
        await AssertFieldErrorAsync(await PutAsync($"{Admin}/footer", new { whatsappMessage = "Hola" }), "whatsappMessage");

    // ---- API-068 ----

    [Fact]
    public async Task Theme_lists_palettes_and_switches_palette()
    {
        var paletas = await JsonAsync(await Client.GetAsync($"{Admin}/tema/paletas"), HttpStatusCode.OK);
        var floreria = paletas.EnumerateArray().Single(p => p.GetProperty("clave").GetString() == "floreria");

        var tema = await JsonAsync(await PutAsync($"{Admin}/tema", new { paletaId = floreria.GetProperty("id").GetGuid() }), HttpStatusCode.OK);

        Assert.Equal("floreria", tema.GetProperty("paleta").GetProperty("clave").GetString());
        Assert.Equal("#2e6a4f", tema.GetProperty("colorMarca").GetString());
        Assert.False(tema.GetProperty("personalizado").GetBoolean());
    }

    [Fact]
    public async Task Custom_colors_are_saved_in_lowercase()
    {
        var tema = await JsonAsync(
            await PutAsync($"{Admin}/tema", new { personalizada = new { colorMarca = "#AA3366", colorAcento = "#0F8F6F" } }),
            HttpStatusCode.OK);

        Assert.Equal("#aa3366", tema.GetProperty("colorMarca").GetString());
        Assert.True(tema.GetProperty("personalizado").GetBoolean());
    }

    [Fact]
    public async Task Invalid_hex_returns_400_on_colorMarca() => await AssertFieldErrorAsync(
        await PutAsync($"{Admin}/tema", new { personalizada = new { colorMarca = "#12345", colorAcento = "#0f8f6f" } }),
        "personalizada.colorMarca");

    [Fact]
    public async Task Unknown_palette_returns_404()
    {
        var response = await PutAsync($"{Admin}/tema", new { paletaId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Palette_and_custom_colors_together_are_rejected() => await AssertFieldErrorAsync(
        await PutAsync($"{Admin}/tema", new { paletaId = Guid.NewGuid(), personalizada = new { colorMarca = "#123456", colorAcento = "#654321" } }),
        "paletaId");

    // ---- API-047 ----

    private static object Tienda(object? spei = null, bool speiActivo = false, bool abierta = true, string? mensaje = null, int? domicilio = null) => new
    {
        tiendaAbierta = abierta,
        mensajeCerrada = mensaje,
        spei,
        whatsappPedidos = "524771234567",
        umbralPocasExistencias = 3,
        limitePedidosPorIp = 30,
        metodosPago = new object[]
        {
            new { clave = "tarjeta", activo = false, vencimientoMinutos = 30 },
            new { clave = "efectivo_mostrador", activo = true, vencimientoMinutos = 1440 },
            new { clave = "efectivo_domicilio", activo = false, vencimientoMinutos = domicilio },
            new { clave = "spei", activo = speiActivo, vencimientoMinutos = 1440 },
        },
    };

    [Fact]
    public async Task Store_settings_save_spei_with_valid_clabe()
    {
        var json = await JsonAsync(
            await PutAsync($"{Admin}/store-settings", Tienda(new { banco = "BBVA", titular = "Florería Pétalos", clabe = "032 180 000118359719" }, speiActivo: true)),
            HttpStatusCode.OK);

        Assert.Equal("032180000118359719", json.GetProperty("spei").GetProperty("clabe").GetString());
        Assert.True(json.GetProperty("metodosPago").EnumerateArray().Single(m => m.GetProperty("clave").GetString() == "spei").GetProperty("activo").GetBoolean());
    }

    [Fact]
    public async Task Clabe_with_wrong_control_digit_returns_400() => await AssertFieldErrorAsync(
        await PutAsync($"{Admin}/store-settings", Tienda(new { banco = "BBVA", titular = "Florería", clabe = "032180000118359710" })),
        "spei.clabe");

    [Fact]
    public async Task Activating_spei_without_data_returns_400() =>
        await AssertFieldErrorAsync(await PutAsync($"{Admin}/store-settings", Tienda(speiActivo: true)), "metodosPago");

    [Fact]
    public async Task Closed_store_without_message_returns_400() =>
        await AssertFieldErrorAsync(await PutAsync($"{Admin}/store-settings", Tienda(abierta: false)), "mensajeCerrada");

    [Fact]
    public async Task Home_delivery_cash_with_expiration_returns_400() =>
        await AssertFieldErrorAsync(await PutAsync($"{Admin}/store-settings", Tienda(domicilio: 60)), "metodosPago[2].vencimientoMinutos");

    // ---- API-002 ----

    [Fact]
    public async Task Changing_home_writes_an_audit_row_with_only_the_changed_fields() => await InRollbackAsync(async sql =>
    {
        await PutAsync($"{Admin}/home", new { title = "Antes del cambio", objective = "Objetivo que no cambia aquí." });
        await PutAsync($"{Admin}/home", new { title = "Después del cambio", objective = "Objetivo que no cambia aquí." });

        var renglon = await sql.ScalarAsync<string>(
            "SELECT accion || '|' || antes::text || '|' || despues::text FROM audit_log " +
            "WHERE entidad = 'site_settings' ORDER BY id DESC LIMIT 1");

        Assert.Equal("cambio|{\"title\": \"Antes del cambio\"}|{\"title\": \"Después del cambio\"}", renglon);
    });
}
