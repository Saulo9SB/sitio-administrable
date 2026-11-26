using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Sitio.Infrastructure.Almacenamiento;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-069 (<c>PUT /tema/logo</c>) y API-028 (<c>PUT /footer/logo</c>): logo PNG, WebP o SVG sanitizado con alt.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class LogosApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Tema = "/api/admin/tema/logo";
    private const string Footer = "/api/admin/footer/logo";

    private const string SvgValido =
        "<?xml version=\"1.0\"?><!-- editor --><svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 200 80\">" +
        "<rect width=\"200\" height=\"80\" fill=\"#ff0066\"/><text x=\"10\" y=\"50\">Luna</text></svg>";

    private const string SvgConScript =
        "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\"><script>alert(document.cookie)</script></svg>";

    /// <summary>Tabla y columna de la clave del logo según el endpoint.</summary>
    private static string ClaveSql(string url) => url == Tema
        ? "SELECT logo_clave FROM tema_configuracion"
        : "SELECT logo_image_key FROM footer_settings";

    private static string Prefijo(string url) => url == Tema ? "tema/logo/" : "footer/logo/";

    private static MultipartFormDataContent Formulario(byte[]? archivo, string? alt, string nombre = "logo.png", string tipo = "image/png")
    {
        var form = new MultipartFormDataContent();
        if (alt is not null)
        {
            form.Add(new StringContent(alt), "alt");
        }

        if (archivo is not null)
        {
            var contenido = new ByteArrayContent(archivo);
            contenido.Headers.ContentType = new MediaTypeHeaderValue(tipo);
            form.Add(contenido, "archivo", nombre);
        }

        return form;
    }

    private static MultipartFormDataContent Svg(string svg, string alt) =>
        Formulario(Encoding.UTF8.GetBytes(svg), alt, "logo.svg", "image/svg+xml");

    /// <summary>Ruta en disco del archivo (las pruebas usan el almacenamiento local).</summary>
    private string Archivo(string clave) =>
        new AlmacenamientoLocal(Factory.Services.GetRequiredService<OpcionesAlmacenamiento>().RutaLocal).Ruta(clave);

    private async Task<string?> ClaveGuardadaAsync(string url)
    {
        string? clave = null;
        await InRollbackAsync(async sql => clave = await sql.ScalarAsync<string?>(ClaveSql(url)));
        return clave;
    }

    private async Task<string> SubirAsync(string url, MultipartFormDataContent form)
    {
        var json = await JsonAsync(await Client.PutAsync(url, form), HttpStatusCode.OK);
        return json.GetProperty("clave").GetString()!;
    }

    [Theory]
    [InlineData(Tema)]
    [InlineData(Footer)]
    public async Task Valid_png_returns_200_and_saves_a_webp_without_exif(string url)
    {
        var json = await JsonAsync(await Client.PutAsync(url, Formulario(ProductosApiTests.Png(1200, 400), "Logo de Florería Luna")), HttpStatusCode.OK);
        var clave = json.GetProperty("clave").GetString()!;

        Assert.StartsWith(Prefijo(url), clave, StringComparison.Ordinal);
        Assert.EndsWith(".webp", clave, StringComparison.Ordinal);
        Assert.Equal("webp", json.GetProperty("formato").GetString());
        Assert.Equal("Logo de Florería Luna", json.GetProperty("alt").GetString());
        Assert.Equal(clave, await ClaveGuardadaAsync(url));

        var bytes = await File.ReadAllBytesAsync(Archivo(clave));
        Assert.Equal("RIFF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal("WEBP", Encoding.ASCII.GetString(bytes, 8, 4));
        using var codec = SKCodec.Create(new SKMemoryStream(bytes));
        Assert.Equal(800, codec.Info.Width); // se reduce al ancho del logo y no se agranda
    }

    [Theory]
    [InlineData(Tema)]
    [InlineData(Footer)]
    public async Task Replacing_the_logo_deletes_the_previous_file(string url)
    {
        var anterior = await SubirAsync(url, Formulario(ProductosApiTests.Png(400, 200), "Logo anterior"));
        Assert.True(File.Exists(Archivo(anterior)));

        var nueva = await SubirAsync(url, Svg(SvgValido, "Logo nuevo en SVG"));

        Assert.EndsWith(".svg", nueva, StringComparison.Ordinal);
        Assert.Equal(nueva, await ClaveGuardadaAsync(url));
        Assert.False(File.Exists(Archivo(anterior)), "El logo anterior debía borrarse.");
        var svg = await File.ReadAllTextAsync(Archivo(nueva));
        Assert.Contains("<rect", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("<!--", svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Tema)]
    [InlineData(Footer)]
    public async Task Svg_with_script_returns_400_on_archivo_and_keeps_the_current_logo(string url)
    {
        var actual = await SubirAsync(url, Formulario(ProductosApiTests.Png(400, 200), "Logo vigente"));

        var json = await JsonAsync(await Client.PutAsync(url, Svg(SvgConScript, "Logo malicioso")), HttpStatusCode.BadRequest);

        Assert.True(json.GetProperty("errors").TryGetProperty("archivo", out _), json.ToString());
        Assert.Equal("svg_inseguro", json.GetProperty("code").GetString());
        Assert.Equal(actual, await ClaveGuardadaAsync(url));
        Assert.True(File.Exists(Archivo(actual)));
    }

    [Theory]
    [InlineData(Tema, "<svg xmlns=\"http://www.w3.org/2000/svg\"><use href=\"https://evil.test/a.svg#x\"/></svg>")]
    [InlineData(Footer, "<svg xmlns=\"http://www.w3.org/2000/svg\" onload=\"alert(1)\"/>")]
    public async Task Svg_with_external_link_or_handler_returns_400(string url, string svg)
    {
        var json = await JsonAsync(await Client.PutAsync(url, Svg(svg, "Logo malicioso")), HttpStatusCode.BadRequest);

        Assert.Equal("svg_inseguro", json.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(Tema)]
    [InlineData(Footer)]
    public async Task File_over_1_mb_returns_400_on_archivo(string url)
    {
        var grande = new byte[(1024 * 1024) + 1];
        ProductosApiTests.Png(400, 200).CopyTo(grande, 0);

        var json = await JsonAsync(await Client.PutAsync(url, Formulario(grande, "Logo muy pesado")), HttpStatusCode.BadRequest);

        Assert.True(json.GetProperty("errors").TryGetProperty("archivo", out _), json.ToString());
        Assert.Equal("archivo_muy_grande", json.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(Tema)]
    [InlineData(Footer)]
    public async Task Jpeg_or_unknown_file_returns_400_formato_invalido(string url)
    {
        using var bmp = new SKBitmap(400, 200);
        using var img = SKImage.FromBitmap(bmp);
        using var jpg = img.Encode(SKEncodedImageFormat.Jpeg, 80);

        var json = await JsonAsync(await Client.PutAsync(url, Formulario(jpg.ToArray(), "Logo en JPG", "logo.jpg", "image/jpeg")), HttpStatusCode.BadRequest);
        Assert.Equal("formato_invalido", json.GetProperty("code").GetString());

        json = await JsonAsync(await Client.PutAsync(url, Formulario("MZ\x90\0"u8.ToArray(), "Logo falso", "logo.png")), HttpStatusCode.BadRequest);
        Assert.Equal("formato_invalido", json.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(Tema)]
    [InlineData(Footer)]
    public async Task Missing_file_returns_400_on_archivo(string url) =>
        await AssertFieldErrorAsync(await Client.PutAsync(url, Formulario(null, "Logo sin archivo")), "archivo");

    [Theory]
    [InlineData(Tema, null)]
    [InlineData(Tema, "   ")]
    [InlineData(Tema, "ab")]          // API-069: mínimo 3
    [InlineData(Tema, 151)]
    [InlineData(Footer, null)]        // API-028: alt obligatorio
    [InlineData(Footer, "Ana")]       // ImageLimits: mínimo 5
    [InlineData(Footer, 151)]
    public async Task Alt_out_of_range_returns_400_on_alt(string url, object? alt)
    {
        var texto = alt is int largo ? new string('a', largo) : (string?)alt;

        await AssertFieldErrorAsync(await Client.PutAsync(url, Formulario(ProductosApiTests.Png(400, 200), texto)), "alt");
    }

    [Fact]
    public async Task Tema_accepts_a_three_character_alt()
    {
        var json = await JsonAsync(await Client.PutAsync(Tema, Formulario(ProductosApiTests.Png(400, 200), " Ana ")), HttpStatusCode.OK);

        Assert.Equal("Ana", json.GetProperty("alt").GetString());
        var tema = await JsonAsync(await Client.GetAsync("/api/admin/tema"), HttpStatusCode.OK);
        Assert.Equal(json.GetProperty("clave").GetString(), tema.GetProperty("logoClave").GetString());
        Assert.Equal("Ana", tema.GetProperty("logoAlt").GetString());
    }

    [Fact]
    public async Task Alt_and_file_errors_are_reported_together()
    {
        var json = await JsonAsync(await Client.PutAsync(Footer, Svg(SvgConScript, "x")), HttpStatusCode.BadRequest);

        var errores = json.GetProperty("errors");
        Assert.True(errores.TryGetProperty("alt", out _), json.ToString());
        Assert.True(errores.TryGetProperty("archivo", out _), json.ToString());
    }

    [Fact]
    public async Task Footer_logo_is_returned_by_get_footer()
    {
        var clave = await SubirAsync(Footer, Svg(SvgValido, "Logo del pie de página"));

        var footer = await JsonAsync(await Client.GetAsync("/api/admin/footer"), HttpStatusCode.OK);

        Assert.Equal(clave, footer.GetProperty("logoImageKey").GetString());
        Assert.Equal("Logo del pie de página", footer.GetProperty("logoAlt").GetString());
    }
}
