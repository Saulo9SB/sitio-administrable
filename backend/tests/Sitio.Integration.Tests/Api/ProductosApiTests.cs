using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using SkiaSharp;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-032: alta rápida de producto en borrador con imagen principal.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class ProductosApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Productos = "/api/admin/products";

    internal static byte[] Png(int ancho, int alto)
    {
        using var bmp = new SKBitmap(ancho, alto);
        using (var lienzo = new SKCanvas(bmp))
        {
            lienzo.Clear(SKColors.White);
            using var rojo = new SKPaint { Color = SKColors.Red };
            lienzo.DrawRect(0, 0, ancho / 4f, alto / 4f, rojo);
        }

        using var img = SKImage.FromBitmap(bmp);
        using var datos = img.Encode(SKEncodedImageFormat.Png, 100);
        return datos.ToArray();
    }

    internal static MultipartFormDataContent Formulario(string? nombre, byte[]? imagen)
    {
        var form = new MultipartFormDataContent();
        if (nombre is not null)
        {
            form.Add(new StringContent(nombre), "nombre");
        }

        if (imagen is not null)
        {
            var archivo = new ByteArrayContent(imagen);
            archivo.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(archivo, "archivo", "foto.png");
        }

        return form;
    }

    private async Task<JsonElement> CrearAsync(string nombre) =>
        await JsonAsync(await Client.PostAsync(Productos, Formulario(nombre, Png(1000, 1000))), HttpStatusCode.Created);

    [Fact]
    public async Task Quick_create_returns_a_draft_with_sku_and_main_image()
    {
        var nombre = Unico("Ramo de rosas rojas");
        var respuesta = await Client.PostAsync(Productos, Formulario(nombre, Png(1000, 1000)));
        var json = await JsonAsync(respuesta, HttpStatusCode.Created);
        var id = json.GetProperty("id").GetGuid();

        Assert.Equal(nombre, json.GetProperty("nombre").GetString());
        Assert.Equal("borrador", json.GetProperty("estado").GetString());
        Assert.Matches("^P-[0-9]{6}$", json.GetProperty("sku").GetString());
        Assert.StartsWith("ramo-de-rosas-rojas-", json.GetProperty("slug").GetString(), StringComparison.Ordinal);
        Assert.StartsWith("productos/", json.GetProperty("imagenPrincipal").GetString(), StringComparison.Ordinal);
        Assert.Equal($"/api/admin/products/{id}", respuesta.Headers.Location?.ToString());
        await InRollbackAsync(async sql => Assert.Equal(1L, await sql.ScalarAsync<long>(
            $"SELECT count(*) FROM producto_imagen WHERE producto_id = '{id}' AND es_principal AND orden = 1 AND ancho = 1000")));
    }

    [Fact]
    public async Task Short_name_gets_a_valid_alt_text()
    {
        var nombre = $"Té{Guid.NewGuid().ToString("N")[..1]}"; // 3 caracteres: menos que el mínimo del alt
        var id = (await CrearAsync(nombre)).GetProperty("id").GetGuid();

        await InRollbackAsync(async sql => Assert.Equal($"Foto de {nombre}", await sql.ScalarAsync<string>(
            $"SELECT texto_alternativo FROM producto_imagen WHERE producto_id = '{id}'")));
    }

    [Fact]
    public async Task Duplicate_name_ignoring_accents_and_case_returns_409_nombre_duplicado()
    {
        var sufijo = Guid.NewGuid().ToString("N")[..8];
        await CrearAsync($"Café de Olla {sufijo}");

        var respuesta = await Client.PostAsync(Productos, Formulario($"CAFE DE OLLA {sufijo}", Png(1000, 1000)));

        await AssertConflictAsync(respuesta, "nombre_duplicado");
    }

    [Fact]
    public async Task Same_slug_gets_a_suffix()
    {
        var nombre = Unico("Globo metálico");
        var primero = await CrearAsync(nombre);
        // Otro nombre que produce el mismo slug ("globo-metalico-xxxx").
        var segundo = await CrearAsync(nombre + "!");

        Assert.NotEqual(primero.GetProperty("slug").GetString(), segundo.GetProperty("slug").GetString());
        Assert.StartsWith(primero.GetProperty("slug").GetString() + "-", segundo.GetProperty("slug").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_image_returns_400_archivo_requerido()
    {
        var json = await JsonAsync(await Client.PostAsync(Productos, Formulario(Unico("Sin imagen"), null)), HttpStatusCode.BadRequest);

        Assert.Equal("archivo_requerido", json.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Small_image_returns_400_imagen_muy_pequena()
    {
        var json = await JsonAsync(await Client.PostAsync(Productos, Formulario(Unico("Imagen chica"), Png(400, 400))), HttpStatusCode.BadRequest);

        Assert.Equal("imagen_muy_pequena", json.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("¡¡!!")]
    public async Task Missing_or_unusable_name_returns_400_on_nombre(string? nombre) =>
        await AssertFieldErrorAsync(await Client.PostAsync(Productos, Formulario(nombre, Png(1000, 1000))), "nombre");
}
