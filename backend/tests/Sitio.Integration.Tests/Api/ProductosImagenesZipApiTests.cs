using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Sitio.AdminApi.Modules;
using Sitio.Integration.Tests.Database;
using static Sitio.Integration.Tests.Api.ProductosApiTests;

namespace Sitio.Integration.Tests.Api;

/// <summary>
/// API-040: importación de imágenes por ZIP (asignación por SKU o código de barras, galería, reporte) y
/// las defensas contra zip slip y zip bomb.
/// </summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class ProductosImagenesZipApiTests(PostgreSqlFixture db) : ProductosTestBase(db)
{
    private const string Importar = $"{Productos}/images/import";

    private static byte[] Zip(params (string Nombre, byte[] Datos)[] entradas)
    {
        using var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (nombre, datos) in entradas)
            {
                using var flujo = zip.CreateEntry(nombre, CompressionLevel.Fastest).Open();
                flujo.Write(datos);
            }
        }

        return memoria.ToArray();
    }

    private static MultipartFormDataContent Archivo(byte[] bytes)
    {
        var contenido = new ByteArrayContent(bytes);
        contenido.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        return new MultipartFormDataContent { { contenido, "archivo", "imagenes.zip" } };
    }

    private async Task AssertRechazadoAsync(byte[] zip, string code)
    {
        var json = await JsonAsync(await Client.PostAsync(Importar, Archivo(zip)), HttpStatusCode.BadRequest);
        Assert.Equal(code, json.GetProperty("code").GetString());
    }

    private Task<long> ImagenesAsync(Guid producto) => ScalarAsync<long>($"SELECT count(*) FROM producto_imagen WHERE producto_id = '{producto}'");

    private async Task<(Guid Id, string Sku, string Nombre)> SinImagenAsync()
    {
        var nombre = Unico("Sin imagen");
        var (id, sku, _) = await ProductoAsync(nombre);
        await ExecCommittedAsync($"DELETE FROM producto_imagen WHERE producto_id = '{id}'");
        return (id, sku, nombre);
    }

    [Fact]
    public async Task Images_are_assigned_by_sku_or_barcode_to_main_or_gallery_and_reported()
    {
        var porSku = await SinImagenAsync();
        var porCodigo = await SinImagenAsync();
        var codigo = Ean13();
        await ExecCommittedAsync($"UPDATE producto SET codigo_barras = '{codigo}' WHERE id = '{porCodigo.Id}'");
        var (conPrincipal, skuConPrincipal, _) = await ProductoAsync();
        var png = Png(1000, 1000);

        var zip = Zip(
            ($"{porSku.Sku.ToLowerInvariant()}.png", png),
            ($"fotos/{codigo}.PNG", png),
            ("fotos/", []),
            ("__MACOSX/._x.png", [1, 2, 3]),
            ($"a/{skuConPrincipal}.png", png),
            ($"b/{skuConPrincipal}.png", png),
            ($"c/{skuConPrincipal}.png", png),
            ($"d/{skuConPrincipal}.png", png),
            ($"e/{skuConPrincipal}.png", png),
            ($"otros/{porSku.Sku}.png", Encoding.UTF8.GetBytes("no soy imagen")),
            ("NO-EXISTE-999.png", png));

        var reporte = await JsonAsync(await Client.PostAsync(Importar, Archivo(zip)), HttpStatusCode.OK);

        Assert.Equal(2, reporte.GetProperty("asignadas").GetInt32());
        Assert.Equal(4, reporte.GetProperty("agregadas").GetInt32());
        Assert.Equal(["NO-EXISTE-999.png"], reporte.GetProperty("noEncontrados").EnumerateArray().Select(n => n.GetString()));
        var rechazadas = reporte.GetProperty("rechazadas").EnumerateArray().Select(r => r.GetProperty("archivo").GetString()).ToList();
        Assert.Equal([$"e/{skuConPrincipal}.png", $"otros/{porSku.Sku}.png"], rechazadas);
        Assert.All(reporte.GetProperty("rechazadas").EnumerateArray(), r => Assert.False(string.IsNullOrWhiteSpace(r.GetProperty("motivo").GetString())));

        Assert.Equal(porSku.Nombre, await ScalarAsync<string>($"SELECT texto_alternativo FROM producto_imagen WHERE producto_id = '{porSku.Id}' AND es_principal"));
        Assert.Equal(1, await ImagenesAsync(porSku.Id));
        Assert.Equal(porCodigo.Nombre, await ScalarAsync<string>($"SELECT texto_alternativo FROM producto_imagen WHERE producto_id = '{porCodigo.Id}' AND es_principal"));
        Assert.Equal(5, await ImagenesAsync(conPrincipal));
        Assert.Equal(1, await ScalarAsync<long>($"SELECT count(*) FROM producto_imagen WHERE producto_id = '{conPrincipal}' AND es_principal"));
    }

    [Theory]
    [InlineData("../fuera.png")]
    [InlineData("fotos/../../fuera.png")]
    [InlineData("/absoluta.png")]
    [InlineData("C:/windows/absoluta.png")]
    [InlineData("fotos\\invertida.png")]
    [InlineData("fotos//doble.png")]
    [InlineData("./punto.png")]
    public async Task Zip_slip_paths_reject_the_whole_zip(string ruta)
    {
        var (id, sku, _) = await SinImagenAsync();

        await AssertRechazadoAsync(Zip(($"{sku}.png", Png(1000, 1000)), (ruta, Png(1000, 1000))), "ruta_insegura");

        Assert.Equal(0, await ImagenesAsync(id));
    }

    [Fact]
    public async Task Zip_bomb_and_size_limits_return_400()
    {
        var cinco = new byte[5 * 1024 * 1024];
        await AssertRechazadoAsync(
            Zip([.. Enumerable.Range(0, 41).Select(i => ($"ceros{i}.png", cinco))]),
            "zip_sospechoso");

        await AssertRechazadoAsync(Zip(("grande.png", new byte[(5 * 1024 * 1024) + 1])), "imagen_muy_grande");

        await AssertRechazadoAsync(
            Zip([.. Enumerable.Range(0, ProductosImagenesZip.MaximoEntradas + 1).Select(i => ($"f{i}.png", new byte[] { 1 }))]),
            "demasiadas_entradas");
    }

    [Fact]
    public async Task Invalid_uploads_return_400()
    {
        var aleatorio = new byte[ProductosImagenesZip.TamanoMaximoZip + 1];
        Random.Shared.NextBytes(aleatorio);
        await AssertRechazadoAsync(aleatorio, "archivo_muy_grande");

        await AssertRechazadoAsync(Encoding.UTF8.GetBytes("no es un zip"), "zip_invalido");

        var json = await JsonAsync(await Client.PostAsync(Importar, new MultipartFormDataContent { { new StringContent("x"), "otro" } }), HttpStatusCode.BadRequest);
        Assert.Equal("archivo_requerido", json.GetProperty("code").GetString());
    }
}
