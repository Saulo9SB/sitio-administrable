using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Infrastructure.Almacenamiento;
using Sitio.Integration.Tests.Database;
using static Sitio.Integration.Tests.Api.ProductosApiTests;

namespace Sitio.Integration.Tests.Api;

/// <summary>
/// API-020 (hero del Home: subir o reemplazar con alt), API-024 (imágenes de sección: agregar varias
/// con máximo 30, todo o nada, y editar alt y leyenda), API-022 (eliminar secciones con sus imágenes y
/// reordenarlas) y API-025 (reemplazar, eliminar y reordenar imágenes de sección).
/// </summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class ImagenesContenidoApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Admin = "/api/admin";
    private const string Hero = $"{Admin}/home/hero";

    private static MultipartFormDataContent FormularioHero(byte[]? imagen, string? alt)
    {
        var form = new MultipartFormDataContent();
        if (alt is not null)
        {
            form.Add(new StringContent(alt), "alt");
        }

        if (imagen is not null)
        {
            form.Add(Archivo(imagen), "archivo", "hero.png");
        }

        return form;
    }

    private static ByteArrayContent Archivo(byte[] imagen)
    {
        var archivo = new ByteArrayContent(imagen);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return archivo;
    }

    /// <summary>Un archivo por elemento, emparejado por índice con <c>alt[i]</c> y <c>leyenda[i]</c>.</summary>
    private static MultipartFormDataContent FormularioSeccion(params (byte[] Imagen, string? Alt, string? Leyenda)[] imagenes)
    {
        var form = new MultipartFormDataContent();
        for (var i = 0; i < imagenes.Length; i++)
        {
            form.Add(Archivo(imagenes[i].Imagen), "archivos", $"foto{i}.png");
            if (imagenes[i].Alt is { } alt)
            {
                form.Add(new StringContent(alt), $"alt[{i}]");
            }

            if (imagenes[i].Leyenda is { } leyenda)
            {
                form.Add(new StringContent(leyenda), $"leyenda[{i}]");
            }
        }

        return form;
    }

    private string RaizAlmacenamiento() => Path.GetFullPath(Factory.Services.GetRequiredService<OpcionesAlmacenamiento>().RutaLocal);

    private bool VariantesExisten(string clave) =>
        ProcesadorImagenes.Anchos.All(a => File.Exists(Path.Combine(RaizAlmacenamiento(), clave.Replace('/', Path.DirectorySeparatorChar), $"{a}.webp")));

    private bool AlgunaVarianteExiste(string clave) =>
        ProcesadorImagenes.Anchos.Any(a => File.Exists(Path.Combine(RaizAlmacenamiento(), clave.Replace('/', Path.DirectorySeparatorChar), $"{a}.webp")));

    /// <summary>Archivos .webp bajo <c>secciones/</c>: para comprobar que un lote rechazado no deja huérfanos.</summary>
    private int ArchivosDeSecciones()
    {
        var dir = Path.Combine(RaizAlmacenamiento(), "secciones");
        return Directory.Exists(dir) ? Directory.GetFiles(dir, "*.webp", SearchOption.AllDirectories).Length : 0;
    }

    private async Task<Guid> CrearSeccionAsync() =>
        (await JsonAsync(await PostAsync($"{Admin}/sections", new { title = Unico("Galería") }), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private Task<HttpResponseMessage> SubirASeccionAsync(Guid seccion, MultipartFormDataContent form) =>
        Client.PostAsync($"{Admin}/sections/{seccion}/images", form);

    private async Task<long> ContarImagenesAsync(Guid seccion)
    {
        long total = 0;
        await InRollbackAsync(async sql => total = await sql.ScalarAsync<long>($"SELECT count(*) FROM section_image WHERE section_id = '{seccion}'"));
        return total;
    }

    // ---------------- API-020: hero ----------------

    [Fact]
    public async Task Valid_hero_returns_200_and_replacing_it_deletes_the_previous_variants()
    {
        var primero = await JsonAsync(await Client.PutAsync(Hero, FormularioHero(Png(1600, 900), "  Fachada de la tienda  ")), HttpStatusCode.OK);
        var clave1 = primero.GetProperty("heroImageKey").GetString()!;

        Assert.StartsWith("home/", clave1, StringComparison.Ordinal);
        Assert.Equal("Fachada de la tienda", primero.GetProperty("heroImageAlt").GetString());
        Assert.True(VariantesExisten(clave1));

        var segundo = await JsonAsync(await Client.PutAsync(Hero, FormularioHero(Png(1800, 1000), "Ramos en el mostrador")), HttpStatusCode.OK);
        var clave2 = segundo.GetProperty("heroImageKey").GetString()!;

        Assert.NotEqual(clave1, clave2);
        Assert.True(VariantesExisten(clave2));
        Assert.False(AlgunaVarianteExiste(clave1));
        var home = await JsonAsync(await Client.GetAsync($"{Admin}/home"), HttpStatusCode.OK);
        Assert.Equal(clave2, home.GetProperty("heroImageKey").GetString());
        Assert.Equal("Ramos en el mostrador", home.GetProperty("heroImageAlt").GetString());
    }

    [Fact]
    public async Task Hero_narrower_than_1600_returns_400_imagen_muy_pequena_and_keeps_the_current_one()
    {
        var antes = (await JsonAsync(await Client.GetAsync($"{Admin}/home"), HttpStatusCode.OK)).GetProperty("heroImageKey").ToString();

        var json = await JsonAsync(await Client.PutAsync(Hero, FormularioHero(Png(1200, 800), "Fachada de la tienda")), HttpStatusCode.BadRequest);

        Assert.Equal("imagen_muy_pequena", json.GetProperty("code").GetString());
        Assert.Equal(antes, (await JsonAsync(await Client.GetAsync($"{Admin}/home"), HttpStatusCode.OK)).GetProperty("heroImageKey").ToString());
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Hero_with_short_or_missing_alt_returns_400_on_alt(string? alt) =>
        await AssertFieldErrorAsync(await Client.PutAsync(Hero, FormularioHero(Png(1600, 900), alt)), "alt");

    [Fact]
    public async Task Hero_alt_over_150_returns_400_on_alt() =>
        await AssertFieldErrorAsync(await Client.PutAsync(Hero, FormularioHero(Png(1600, 900), new string('a', 151))), "alt");

    [Fact]
    public async Task Hero_without_file_returns_400_archivo_requerido()
    {
        var json = await JsonAsync(await Client.PutAsync(Hero, FormularioHero(null, "Fachada de la tienda")), HttpStatusCode.BadRequest);

        Assert.Equal("archivo_requerido", json.GetProperty("code").GetString());
    }

    // ---------------- API-024: imágenes de sección ----------------

    [Fact]
    public async Task Section_with_two_images_returns_201_in_order_with_alt_and_caption()
    {
        var seccion = await CrearSeccionAsync();

        var respuesta = await SubirASeccionAsync(seccion, FormularioSeccion(
            (Png(1000, 800), "Ramo de rosas rojas", "  Nuestro ramo más pedido  "),
            (Png(900, 900), "Arreglo de girasoles", null)));
        var json = await JsonAsync(respuesta, HttpStatusCode.Created);

        Assert.Equal($"/api/admin/sections/{seccion}", respuesta.Headers.Location?.ToString());
        var imagenes = json.GetProperty("images").EnumerateArray().ToList();
        Assert.Equal(2, imagenes.Count);
        Assert.Equal("Ramo de rosas rojas", imagenes[0].GetProperty("altText").GetString());
        Assert.Equal("Nuestro ramo más pedido", imagenes[0].GetProperty("caption").GetString());
        Assert.Equal(1, imagenes[0].GetProperty("sortOrder").GetInt32());
        Assert.Equal(1000, imagenes[0].GetProperty("width").GetInt32());
        Assert.Equal("Arreglo de girasoles", imagenes[1].GetProperty("altText").GetString());
        Assert.Equal(JsonValueKind.Null, imagenes[1].GetProperty("caption").ValueKind);
        Assert.Equal(2, imagenes[1].GetProperty("sortOrder").GetInt32());
        Assert.All(imagenes, i => Assert.True(VariantesExisten(i.GetProperty("imageKey").GetString()!)));

        // Un segundo lote se agrega al final.
        var otro = await JsonAsync(await SubirASeccionAsync(seccion, FormularioSeccion((Png(800, 600), "Caja de tulipanes", null))), HttpStatusCode.Created);
        Assert.Equal(3, otro.GetProperty("images")[2].GetProperty("sortOrder").GetInt32());
    }

    [Fact]
    public async Task Image_31_returns_409_limite_imagenes_and_saves_nothing_from_the_batch()
    {
        var seccion = await CrearSeccionAsync();
        await ExecCommittedAsync(
            "INSERT INTO section_image (id, section_id, image_key, alt_text, sort_order, width, height, created_at, updated_at, updated_by) " +
            $"SELECT md5('{seccion}' || g)::uuid, '{seccion}', 'secciones/previa' || g, 'Imagen previa', g, 1600, 900, now(), now(), 'prueba' " +
            "FROM generate_series(1, 29) g;");
        var archivosAntes = ArchivosDeSecciones();

        // 29 + 2 = 31: se rechaza el lote completo, aunque la primera sí cabría.
        await AssertConflictAsync(await SubirASeccionAsync(seccion, FormularioSeccion(
            (Png(800, 600), "Primera del lote", null), (Png(800, 600), "Segunda del lote", null))), "limite_imagenes");
        Assert.Equal(29L, await ContarImagenesAsync(seccion));
        Assert.Equal(archivosAntes, ArchivosDeSecciones());

        // La 30 entra; la 31 no.
        await JsonAsync(await SubirASeccionAsync(seccion, FormularioSeccion((Png(800, 600), "Imagen treinta", null))), HttpStatusCode.Created);
        var archivosCon30 = ArchivosDeSecciones();
        await AssertConflictAsync(await SubirASeccionAsync(seccion, FormularioSeccion((Png(800, 600), "Imagen treinta y uno", null))), "limite_imagenes");
        Assert.Equal(30L, await ContarImagenesAsync(seccion));
        Assert.Equal(archivosCon30, ArchivosDeSecciones());
    }

    [Fact]
    public async Task Batch_with_one_small_image_returns_400_and_uploads_nothing()
    {
        var seccion = await CrearSeccionAsync();
        var archivosAntes = ArchivosDeSecciones();

        var json = await JsonAsync(await SubirASeccionAsync(seccion, FormularioSeccion(
            (Png(800, 600), "Imagen válida", null), (Png(400, 300), "Imagen chica", null))), HttpStatusCode.BadRequest);

        Assert.Equal("imagen_muy_pequena", json.GetProperty("code").GetString());
        Assert.Equal(1, json.GetProperty("indice").GetInt32());
        Assert.Equal(0L, await ContarImagenesAsync(seccion));
        Assert.Equal(archivosAntes, ArchivosDeSecciones());
    }

    [Fact]
    public async Task Batch_with_missing_alt_or_long_caption_returns_400_on_the_indexed_field()
    {
        var seccion = await CrearSeccionAsync();

        var json = await JsonAsync(await SubirASeccionAsync(seccion, FormularioSeccion(
            (Png(800, 600), "Imagen válida", new string('l', 301)), (Png(800, 600), null, null))), HttpStatusCode.BadRequest);

        var errores = json.GetProperty("errors");
        Assert.True(errores.TryGetProperty("leyenda[0]", out _), errores.ToString());
        Assert.True(errores.TryGetProperty("alt[1]", out _), errores.ToString());
        Assert.False(errores.TryGetProperty("alt[0]", out _), errores.ToString());
        Assert.Equal(0L, await ContarImagenesAsync(seccion));
    }

    [Fact]
    public async Task Text_without_a_matching_file_returns_400()
    {
        var seccion = await CrearSeccionAsync();
        var form = FormularioSeccion((Png(800, 600), "Imagen válida", null));
        form.Add(new StringContent("Alt sin archivo"), "alt[1]");

        await AssertFieldErrorAsync(await SubirASeccionAsync(seccion, form), "alt[1]");
    }

    [Fact]
    public async Task Upload_to_missing_section_returns_404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await SubirASeccionAsync(Guid.CreateVersion7(), FormularioSeccion((Png(800, 600), "Imagen válida", null)))).StatusCode);

    [Fact]
    public async Task Put_section_image_edits_alt_and_caption()
    {
        var seccion = await CrearSeccionAsync();
        var subida = await JsonAsync(await SubirASeccionAsync(seccion, FormularioSeccion((Png(800, 600), "Alt original", "Leyenda original"))), HttpStatusCode.Created);
        var id = subida.GetProperty("images")[0].GetProperty("id").GetGuid();

        var json = await JsonAsync(await PutAsync($"{Admin}/section-images/{id}", new { alt = "  Alt corregido  ", leyenda = "Leyenda nueva" }), HttpStatusCode.OK);

        Assert.Equal("Alt corregido", json.GetProperty("altText").GetString());
        Assert.Equal("Leyenda nueva", json.GetProperty("caption").GetString());
        var detalle = await JsonAsync(await Client.GetAsync($"{Admin}/sections/{seccion}"), HttpStatusCode.OK);
        Assert.Equal("Alt corregido", detalle.GetProperty("images")[0].GetProperty("altText").GetString());

        // Leyenda vacía = quitarla.
        var sinLeyenda = await JsonAsync(await PutAsync($"{Admin}/section-images/{id}", new { alt = "Alt corregido", leyenda = " " }), HttpStatusCode.OK);
        Assert.Equal(JsonValueKind.Null, sinLeyenda.GetProperty("caption").ValueKind);
    }

    [Fact]
    public async Task Put_section_image_with_caption_over_300_or_short_alt_returns_400()
    {
        var seccion = await CrearSeccionAsync();
        var subida = await JsonAsync(await SubirASeccionAsync(seccion, FormularioSeccion((Png(800, 600), "Alt original", null))), HttpStatusCode.Created);
        var id = subida.GetProperty("images")[0].GetProperty("id").GetGuid();

        await AssertFieldErrorAsync(await PutAsync($"{Admin}/section-images/{id}", new { alt = "Alt válido", leyenda = new string('l', 301) }), "leyenda");
        await AssertFieldErrorAsync(await PutAsync($"{Admin}/section-images/{id}", new { alt = "abc" }), "alt");
        await JsonAsync(await PutAsync($"{Admin}/section-images/{id}", new { alt = "Alt válido", leyenda = new string('l', 300) }), HttpStatusCode.OK);
    }

    [Fact]
    public async Task Put_missing_section_image_returns_404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync($"{Admin}/section-images/{Guid.CreateVersion7()}", new { alt = "Alt válido" })).StatusCode);

    // ---------------- API-022: eliminar y reordenar secciones ----------------

    private async Task<List<JsonElement>> ListarSeccionesAsync() =>
        (await JsonAsync(await Client.GetAsync($"{Admin}/sections"), HttpStatusCode.OK)).EnumerateArray().ToList();

    private static List<Guid> Ids(IEnumerable<JsonElement> elementos) => elementos.Select(e => e.GetProperty("id").GetGuid()).ToList();

    private static void AssertOrdenConsecutivo(IEnumerable<JsonElement> elementos) =>
        Assert.Equal(Enumerable.Range(1, elementos.Count()), elementos.Select(e => e.GetProperty("sortOrder").GetInt32()));

    [Fact]
    public async Task Delete_section_removes_its_images_and_files_and_compacts_the_order()
    {
        var a = await CrearSeccionAsync();
        var b = await CrearSeccionAsync();
        var c = await CrearSeccionAsync();
        var subida = await JsonAsync(await SubirASeccionAsync(b, FormularioSeccion(
            (Png(800, 600), "Ramo de rosas rojas", null), (Png(800, 600), "Arreglo de girasoles", null))), HttpStatusCode.Created);
        var claves = subida.GetProperty("images").EnumerateArray().Select(i => i.GetProperty("imageKey").GetString()!).ToList();
        Assert.All(claves, k => Assert.True(VariantesExisten(k)));
        var ordenC = (await ListarSeccionesAsync()).Single(s => s.GetProperty("id").GetGuid() == c).GetProperty("sortOrder").GetInt32();

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"{Admin}/sections/{b}")).StatusCode);

        Assert.Equal(0L, await ContarImagenesAsync(b));
        Assert.All(claves, k => Assert.False(AlgunaVarianteExiste(k)));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"{Admin}/sections/{b}")).StatusCode);
        var lista = await ListarSeccionesAsync();
        AssertOrdenConsecutivo(lista);
        Assert.DoesNotContain(b, Ids(lista));
        Assert.Contains(a, Ids(lista));
        Assert.Equal(ordenC - 1, lista.Single(s => s.GetProperty("id").GetGuid() == c).GetProperty("sortOrder").GetInt32());
    }

    [Fact]
    public async Task Delete_missing_section_returns_404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync($"{Admin}/sections/{Guid.CreateVersion7()}")).StatusCode);

    [Fact]
    public async Task Reorder_sections_with_the_full_list_returns_200_in_that_order()
    {
        await CrearSeccionAsync();
        await CrearSeccionAsync();
        var invertidos = Ids(await ListarSeccionesAsync());
        invertidos.Reverse();

        var json = await JsonAsync(await PutAsync($"{Admin}/sections/order", new { ids = invertidos }), HttpStatusCode.OK);

        var lista = json.EnumerateArray().ToList();
        Assert.Equal(invertidos, Ids(lista));
        AssertOrdenConsecutivo(lista);
        Assert.Equal(invertidos, Ids(await ListarSeccionesAsync()));
    }

    [Fact]
    public async Task Reorder_sections_incomplete_repeated_or_with_foreign_ids_returns_400_and_keeps_the_order()
    {
        await CrearSeccionAsync();
        await CrearSeccionAsync();
        var actuales = Ids(await ListarSeccionesAsync());

        await AssertFieldErrorAsync(await PutAsync($"{Admin}/sections/order", new { ids = actuales.Skip(1) }), "ids");
        await AssertFieldErrorAsync(await PutAsync($"{Admin}/sections/order", new { ids = actuales.Skip(1).Append(Guid.CreateVersion7()) }), "ids");
        await AssertFieldErrorAsync(await PutAsync($"{Admin}/sections/order", new { ids = actuales.Append(actuales[0]) }), "ids");
        await AssertFieldErrorAsync(await PutAsync($"{Admin}/sections/order", new { ids = Array.Empty<Guid>() }), "ids");

        Assert.Equal(actuales, Ids(await ListarSeccionesAsync()));
    }

    // ---------------- API-025: reemplazar, eliminar y reordenar imágenes de sección ----------------

    private async Task<(Guid Seccion, List<JsonElement> Imagenes)> SeccionConImagenesAsync(int cuantas)
    {
        var seccion = await CrearSeccionAsync();
        var lote = Enumerable.Range(0, cuantas).Select(i => (Png(800, 600), (string?)$"Imagen número {i}", (string?)$"Leyenda {i}")).ToArray();
        var json = await JsonAsync(await SubirASeccionAsync(seccion, FormularioSeccion(lote)), HttpStatusCode.Created);
        return (seccion, json.GetProperty("images").EnumerateArray().ToList());
    }

    /// <summary>Campo <c>archivo</c> de <c>PUT /section-images/{id}/file</c>; un arreglo vacío manda el archivo sin contenido.</summary>
    private static MultipartFormDataContent FormularioArchivo(byte[] imagen) => new() { { Archivo(imagen), "archivo", "nueva.png" } };

    [Fact]
    public async Task Replace_section_image_file_keeps_alt_caption_and_order_and_deletes_the_old_variants()
    {
        var (seccion, imagenes) = await SeccionConImagenesAsync(2);
        var id = imagenes[1].GetProperty("id").GetGuid();
        var anterior = imagenes[1].GetProperty("imageKey").GetString()!;

        var json = await JsonAsync(await Client.PutAsync($"{Admin}/section-images/{id}/file", FormularioArchivo(Png(1200, 900))), HttpStatusCode.OK);

        var nueva = json.GetProperty("imageKey").GetString()!;
        Assert.NotEqual(anterior, nueva);
        Assert.StartsWith("secciones/", nueva, StringComparison.Ordinal);
        Assert.Equal("Imagen número 1", json.GetProperty("altText").GetString());
        Assert.Equal("Leyenda 1", json.GetProperty("caption").GetString());
        Assert.Equal(2, json.GetProperty("sortOrder").GetInt32());
        Assert.Equal(1200, json.GetProperty("width").GetInt32());
        Assert.Equal(900, json.GetProperty("height").GetInt32());
        Assert.True(VariantesExisten(nueva));
        Assert.False(AlgunaVarianteExiste(anterior));
        var detalle = await JsonAsync(await Client.GetAsync($"{Admin}/sections/{seccion}"), HttpStatusCode.OK);
        Assert.Equal(nueva, detalle.GetProperty("images")[1].GetProperty("imageKey").GetString());
    }

    [Fact]
    public async Task Replace_section_image_with_small_or_missing_file_returns_400_and_keeps_the_current_one()
    {
        var (_, imagenes) = await SeccionConImagenesAsync(1);
        var id = imagenes[0].GetProperty("id").GetGuid();
        var clave = imagenes[0].GetProperty("imageKey").GetString()!;
        var archivosAntes = ArchivosDeSecciones();

        var chica = await JsonAsync(await Client.PutAsync($"{Admin}/section-images/{id}/file", FormularioArchivo(Png(400, 300))), HttpStatusCode.BadRequest);
        Assert.Equal("imagen_muy_pequena", chica.GetProperty("code").GetString());
        var sinArchivo = await JsonAsync(await Client.PutAsync($"{Admin}/section-images/{id}/file", FormularioArchivo([])), HttpStatusCode.BadRequest);
        Assert.Equal("archivo_requerido", sinArchivo.GetProperty("code").GetString());

        Assert.True(VariantesExisten(clave));
        Assert.Equal(archivosAntes, ArchivosDeSecciones());
        Assert.Equal(HttpStatusCode.NotFound,
            (await Client.PutAsync($"{Admin}/section-images/{Guid.CreateVersion7()}/file", FormularioArchivo(Png(800, 600)))).StatusCode);
    }

    [Fact]
    public async Task Delete_section_image_compacts_the_order_and_deletes_its_files()
    {
        var (seccion, imagenes) = await SeccionConImagenesAsync(3);
        var clave = imagenes[0].GetProperty("imageKey").GetString()!;

        var json = await JsonAsync(await Client.DeleteAsync($"{Admin}/section-images/{imagenes[0].GetProperty("id").GetGuid()}"), HttpStatusCode.OK);

        Assert.False(json.GetProperty("seccionOculta").GetBoolean());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("mensaje").ValueKind);
        var restantes = json.GetProperty("seccion").GetProperty("images").EnumerateArray().ToList();
        Assert.Equal(Ids(imagenes.Skip(1)), Ids(restantes));
        AssertOrdenConsecutivo(restantes);
        Assert.False(AlgunaVarianteExiste(clave));
        Assert.Equal(2L, await ContarImagenesAsync(seccion));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync($"{Admin}/section-images/{imagenes[0].GetProperty("id").GetGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Deleting_the_last_image_of_a_visible_section_hides_it_and_warns()
    {
        var (seccion, imagenes) = await SeccionConImagenesAsync(1);
        await JsonAsync(await PostAsync($"{Admin}/sections/{seccion}/visibility", new { visible = true }), HttpStatusCode.OK);

        var json = await JsonAsync(await Client.DeleteAsync($"{Admin}/section-images/{imagenes[0].GetProperty("id").GetGuid()}"), HttpStatusCode.OK);

        Assert.True(json.GetProperty("seccionOculta").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("mensaje").GetString()));
        Assert.False(json.GetProperty("seccion").GetProperty("isVisible").GetBoolean());
        Assert.Contains("seccion_oculta_sin_imagenes", json.GetProperty("seccion").GetProperty("avisos").EnumerateArray().Select(a => a.GetString()));
        Assert.False((await JsonAsync(await Client.GetAsync($"{Admin}/sections/{seccion}"), HttpStatusCode.OK)).GetProperty("isVisible").GetBoolean());
    }

    [Fact]
    public async Task Deleting_the_last_image_of_a_hidden_section_does_not_warn()
    {
        var (_, imagenes) = await SeccionConImagenesAsync(1);

        var json = await JsonAsync(await Client.DeleteAsync($"{Admin}/section-images/{imagenes[0].GetProperty("id").GetGuid()}"), HttpStatusCode.OK);

        Assert.False(json.GetProperty("seccionOculta").GetBoolean());
        Assert.Empty(json.GetProperty("seccion").GetProperty("avisos").EnumerateArray());
    }

    [Fact]
    public async Task Reorder_section_images_with_the_full_list_returns_200_in_that_order()
    {
        var (seccion, imagenes) = await SeccionConImagenesAsync(3);
        var invertidos = Ids(imagenes);
        invertidos.Reverse();

        var json = await JsonAsync(await PutAsync($"{Admin}/sections/{seccion}/images/order", new { ids = invertidos }), HttpStatusCode.OK);

        var lista = json.GetProperty("images").EnumerateArray().ToList();
        Assert.Equal(invertidos, Ids(lista));
        AssertOrdenConsecutivo(lista);
        Assert.Equal("Imagen número 2", lista[0].GetProperty("altText").GetString());
    }

    [Fact]
    public async Task Reorder_section_images_with_ids_from_another_section_or_incomplete_returns_400_and_keeps_the_order()
    {
        var (seccion, imagenes) = await SeccionConImagenesAsync(2);
        var (_, ajenas) = await SeccionConImagenesAsync(1);
        var url = $"{Admin}/sections/{seccion}/images/order";
        var propias = Ids(imagenes);

        await AssertFieldErrorAsync(await PutAsync(url, new { ids = propias.Append(ajenas[0].GetProperty("id").GetGuid()) }), "ids");
        await AssertFieldErrorAsync(await PutAsync(url, new { ids = new[] { propias[1], ajenas[0].GetProperty("id").GetGuid() } }), "ids");
        await AssertFieldErrorAsync(await PutAsync(url, new { ids = propias.Take(1) }), "ids");
        await AssertFieldErrorAsync(await PutAsync(url, new { ids = new[] { propias[0], propias[0] } }), "ids");

        var detalle = await JsonAsync(await Client.GetAsync($"{Admin}/sections/{seccion}"), HttpStatusCode.OK);
        Assert.Equal(propias, Ids(detalle.GetProperty("images").EnumerateArray()));
        Assert.Equal(HttpStatusCode.NotFound,
            (await PutAsync($"{Admin}/sections/{Guid.CreateVersion7()}/images/order", new { ids = propias })).StatusCode);
    }
}
