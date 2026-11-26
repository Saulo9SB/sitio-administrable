using System.Net;
using System.Net.Http.Headers;
using System.Buffers.Binary;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-010 (activar/desactivar empresa), API-023 (visibilidad de sección) y API-016 (validar imagen).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class Lote2ApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private static string LetrasAleatorias(int n) => new([.. Enumerable.Range(0, n).Select(_ => (char)('A' + Random.Shared.Next(26)))]);

    private const string Admin = "/api/admin";

    private async Task<Guid> EmpresaAsync()
    {
        var abreviatura = "Z" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var rfc = LetrasAleatorias(3) + FechaHomoclaveRfc();
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var json = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura, razonSocial = "EMPRESA LOTE DOS", tipoPersona = "moral", rfc, regimenFiscal = "601",
            regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        return json.GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Company_with_active_branches_cannot_be_deactivated_and_the_409_lists_them()
    {
        var empresa = await EmpresaAsync();
        await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa}/sucursales", new { abreviatura = "CENTRO", nombre = "Centro" }), HttpStatusCode.Created);

        var json = await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa}/desactivar", new { }), HttpStatusCode.Conflict);

        Assert.Equal("empresa_con_sucursales_activas", json.GetProperty("code").GetString());
        Assert.Equal("CENTRO", Assert.Single(json.GetProperty("sucursales").EnumerateArray()).GetProperty("abreviatura").GetString());
    }

    [Fact]
    public async Task Company_without_branches_is_deactivated_and_reactivated()
    {
        var empresa = await EmpresaAsync();
        Assert.False((await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa}/desactivar", new { }), HttpStatusCode.OK)).GetProperty("activa").GetBoolean());
        Assert.True((await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa}/activar", new { }), HttpStatusCode.OK)).GetProperty("activa").GetBoolean());
    }

    [Fact]
    public async Task Showing_a_section_without_images_returns_409()
    {
        var seccion = await JsonAsync(await PostAsync($"{Admin}/sections", new { title = Unico("Vacía") }), HttpStatusCode.Created);
        await AssertConflictAsync(
            await PostAsync($"{Admin}/sections/{seccion.GetProperty("id").GetGuid()}/visibility", new { visible = true }), "seccion_sin_imagenes");
    }

    [Fact]
    public async Task Hiding_a_section_is_always_allowed()
    {
        var seccion = await JsonAsync(await PostAsync($"{Admin}/sections", new { title = Unico("Oculta") }), HttpStatusCode.Created);
        var json = await JsonAsync(await PostAsync($"{Admin}/sections/{seccion.GetProperty("id").GetGuid()}/visibility", new { visible = false }), HttpStatusCode.OK);
        Assert.False(json.GetProperty("isVisible").GetBoolean());
    }

    private static byte[] Png(int ancho, int alto)
    {
        var b = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13 }.CopyTo(b, 0);
        "IHDR"u8.CopyTo(b.AsSpan(12));
        BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(16), ancho);
        BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(20), alto);
        return b;
    }

    private async Task<HttpResponseMessage> ValidarAsync(byte[] contenido, string nombre, string uso)
    {
        using var form = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(contenido);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(archivo, "archivo", nombre);
        form.Add(new StringContent(uso), "uso");
        return await Client.PostAsync($"{Admin}/imagenes/validar", form);
    }

    [Fact]
    public async Task Valid_image_returns_its_real_format_and_size()
    {
        var json = await JsonAsync(await ValidarAsync(Png(1920, 1080), "foto.jpg", "hero"), HttpStatusCode.OK);
        Assert.Equal("png", json.GetProperty("formato").GetString());
        Assert.Equal(1920, json.GetProperty("ancho").GetInt32());
    }

    [Fact]
    public async Task Renamed_exe_returns_400_formato_invalido()
    {
        var json = await JsonAsync(await ValidarAsync([0x4D, 0x5A, 0x90, 0, 3, 0, 0, 0], "virus.jpg", "producto"), HttpStatusCode.BadRequest);
        Assert.Equal("formato_invalido", json.GetProperty("code").GetString());
    }
}
