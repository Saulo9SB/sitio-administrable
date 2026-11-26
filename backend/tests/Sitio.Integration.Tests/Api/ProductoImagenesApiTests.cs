using System.Net.Http.Json;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-036: galería de imágenes del producto (hasta 5, una principal, alt obligatorio).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class ProductoImagenesApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Productos = "/api/admin/products";

    private async Task<Guid> CrearProductoAsync(string nombre)
    {
        var json = await JsonAsync(await Client.PostAsync(Productos, ProductosApiTests.Formulario(nombre, ProductosApiTests.Png(1000, 1000))), HttpStatusCode.Created);
        return json.GetProperty("id").GetGuid();
    }

    private static MultipartFormDataContent FormularioImagen(byte[] imagen, string alt)
    {
        var form = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(imagen);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(archivo, "archivo", "foto.png");
        form.Add(new StringContent(alt), "alt");
        return form;
    }

    private static MultipartFormDataContent FormularioArchivo(byte[] imagen)
    {
        var form = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(imagen);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(archivo, "archivo", "foto.png");
        return form;
    }

    [Fact]
    public async Task Add_up_to_five_images_ok_and_sixth_returns_409_limite_imagenes()
    {
        var id = await CrearProductoAsync(Unico("Producto con galería"));
        var altBase = "Foto de producto número ";

        // La primera ya existe (principal) → agregamos 4 más
        for (int i = 2; i <= 5; i++)
        {
            var respuesta = await Client.PostAsync($"{Productos}/{id}/images", FormularioImagen(ProductosApiTests.Png(1000, 1000), $"{altBase}{i}"));
            Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        }

        // La sexta debe fallar
        var sexta = await Client.PostAsync($"{Productos}/{id}/images", FormularioImagen(ProductosApiTests.Png(1000, 1000), $"{altBase}6"));
        await AssertConflictAsync(sexta, "limite_imagenes");
    }

    [Fact]
    public async Task Change_principal_leaves_exactly_one_principal()
    {
        var id = await CrearProductoAsync(Unico("Cambio principal"));
        // Agregar 2 imágenes más
        var img2 = await JsonAsync(await Client.PostAsync($"{Productos}/{id}/images", FormularioImagen(ProductosApiTests.Png(1000, 1000), "Segunda imagen")), HttpStatusCode.Created);
        var img3 = await JsonAsync(await Client.PostAsync($"{Productos}/{id}/images", FormularioImagen(ProductosApiTests.Png(1000, 1000), "Tercera imagen")), HttpStatusCode.Created);

        var id2 = img2.GetProperty("id").GetGuid();
        var id3 = img3.GetProperty("id").GetGuid();

        // Cambiar principal a la segunda
        var put2 = await Client.PutAsJsonAsync($"{Productos}/{id}/images/{id2}", new { alt = (string?)null, esPrincipal = true });
        Assert.Equal(HttpStatusCode.OK, put2.StatusCode);

        // Verificar en BD que solo hay una principal
        await InRollbackAsync(async sql =>
        {
            var count = await sql.ScalarAsync<long>($"SELECT count(*) FROM producto_imagen WHERE producto_id = '{id}' AND es_principal");
            Assert.Equal(1L, count);
        });

        // Cambiar principal a la tercera
        var put3 = await Client.PutAsJsonAsync($"{Productos}/{id}/images/{id3}", new { alt = (string?)null, esPrincipal = true });
        Assert.Equal(HttpStatusCode.OK, put3.StatusCode);

        await InRollbackAsync(async sql =>
        {
            var count = await sql.ScalarAsync<long>($"SELECT count(*) FROM producto_imagen WHERE producto_id = '{id}' AND es_principal");
            Assert.Equal(1L, count);
        });
    }

    [Fact]
    public async Task Unset_principal_returns_409_principal_requerida()
    {
        var id = await CrearProductoAsync(Unico("Desmarcar principal"));
        var img = await JsonAsync(await Client.PostAsync($"{Productos}/{id}/images", FormularioImagen(ProductosApiTests.Png(1000, 1000), "Otra imagen")), HttpStatusCode.Created);
        var idImg = img.GetProperty("id").GetGuid();

        // Intentar desmarcar la principal (la primera)
        var principal = await JsonAsync(await Client.GetAsync($"{Productos}/{id}/images"), HttpStatusCode.OK);
        var idPrincipal = principal.EnumerateArray().First(e => e.GetProperty("esPrincipal").GetBoolean()).GetProperty("id").GetGuid();

        var put = await Client.PutAsJsonAsync($"{Productos}/{id}/images/{idPrincipal}", new { alt = (string?)null, esPrincipal = false });
        await AssertConflictAsync(put, "principal_requerida");
    }

    [Fact]
    public async Task Delete_principal_returns_409_principal_requerida()
    {
        var id = await CrearProductoAsync(Unico("Borrar principal"));
        var principal = await JsonAsync(await Client.GetAsync($"{Productos}/{id}/images"), HttpStatusCode.OK);
        var idPrincipal = principal.EnumerateArray().First(e => e.GetProperty("esPrincipal").GetBoolean()).GetProperty("id").GetGuid();

        var del = await Client.DeleteAsync($"{Productos}/{id}/images/{idPrincipal}");
        await AssertConflictAsync(del, "principal_requerida");
    }

    [Fact]
    public async Task Delete_non_principal_returns_204_and_renumbers_order()
    {
        var id = await CrearProductoAsync(Unico("Borrar no principal"));
        // Agregar 3 imágenes más (total 4)
        for (int i = 2; i <= 4; i++)
        {
            await JsonAsync(await Client.PostAsync($"{Productos}/{id}/images", FormularioImagen(ProductosApiTests.Png(1000, 1000), $"Imagen {i}")), HttpStatusCode.Created);
        }

        var lista = await JsonAsync(await Client.GetAsync($"{Productos}/{id}/images"), HttpStatusCode.OK);
        var ids = lista.EnumerateArray().Select(e => e.GetProperty("id").GetGuid()).ToArray();
        var ordenes = lista.EnumerateArray().Select(e => e.GetProperty("orden").GetInt32()).ToArray();
        Assert.Equal([1, 2, 3, 4], ordenes);

        // Borrar la segunda (orden 2)
        var del = await Client.DeleteAsync($"{Productos}/{id}/images/{ids[1]}");
        Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);

        // Verificar que el orden quedó 1,2,3
        var lista2 = await JsonAsync(await Client.GetAsync($"{Productos}/{id}/images"), HttpStatusCode.OK);
        var ordenes2 = lista2.EnumerateArray().Select(e => e.GetProperty("orden").GetInt32()).ToArray();
        Assert.Equal([1, 2, 3], ordenes2);
    }

    [Fact]
    public async Task Reorder_incomplete_ids_returns_409_orden_incompleto()
    {
        var id = await CrearProductoAsync(Unico("Reordenar incompleto"));
        await JsonAsync(await Client.PostAsync($"{Productos}/{id}/images", FormularioImagen(ProductosApiTests.Png(1000, 1000), "Imagen 2")), HttpStatusCode.Created);

        var lista = await JsonAsync(await Client.GetAsync($"{Productos}/{id}/images"), HttpStatusCode.OK);
        var ids = lista.EnumerateArray().Select(e => e.GetProperty("id").GetGuid()).ToArray();

        // Enviar solo un id
        var put = await Client.PutAsJsonAsync($"{Productos}/{id}/images/orden", new { ids = new[] { ids[0] } });
        await AssertConflictAsync(put, "orden_incompleto");

        // Enviar ids repetidos
        var put2 = await Client.PutAsJsonAsync($"{Productos}/{id}/images/orden", new { ids = new[] { ids[0], ids[0] } });
        await AssertConflictAsync(put2, "orden_incompleto");

        // Enviar id inexistente
        var put3 = await Client.PutAsJsonAsync($"{Productos}/{id}/images/orden", new { ids = new[] { ids[0], Guid.NewGuid() } });
        await AssertConflictAsync(put3, "orden_incompleto");
    }

    [Fact]
    public async Task Reorder_complete_changes_order()
    {
        var id = await CrearProductoAsync(Unico("Reordenar completo"));
        await JsonAsync(await Client.PostAsync($"{Productos}/{id}/images", FormularioImagen(ProductosApiTests.Png(1000, 1000), "Imagen 2")), HttpStatusCode.Created);
        await JsonAsync(await Client.PostAsync($"{Productos}/{id}/images", FormularioImagen(ProductosApiTests.Png(1000, 1000), "Imagen 3")), HttpStatusCode.Created);

        var lista = await JsonAsync(await Client.GetAsync($"{Productos}/{id}/images"), HttpStatusCode.OK);
        var ids = lista.EnumerateArray().Select(e => e.GetProperty("id").GetGuid()).ToArray();
        // Orden original: ids[0], ids[1], ids[2]
        // Nuevo orden: ids[2], ids[0], ids[1]
        var nuevoOrden = new[] { ids[2], ids[0], ids[1] };

        var put = await Client.PutAsJsonAsync($"{Productos}/{id}/images/orden", new { ids = nuevoOrden });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var lista2 = await JsonAsync(await Client.GetAsync($"{Productos}/{id}/images"), HttpStatusCode.OK);
        var ids2 = lista2.EnumerateArray().Select(e => e.GetProperty("id").GetGuid()).ToArray();
        Assert.Equal(nuevoOrden, ids2);
    }

    [Fact]
    public async Task Alt_too_short_returns_400_errors_alt()
    {
        var id = await CrearProductoAsync(Unico("Alt corto"));
        var respuesta = await Client.PostAsync($"{Productos}/{id}/images", FormularioImagen(ProductosApiTests.Png(1000, 1000), "ab")); // 2 chars < 5
        await AssertFieldErrorAsync(respuesta, "alt");
    }

    [Fact]
    public async Task Replace_file_changes_imagenclave_keeps_order()
    {
        var id = await CrearProductoAsync(Unico("Reemplazar archivo"));
        var img = await JsonAsync(await Client.PostAsync($"{Productos}/{id}/images", FormularioImagen(ProductosApiTests.Png(1000, 1000), "Imagen para reemplazar")), HttpStatusCode.Created);
        var idImg = img.GetProperty("id").GetGuid();
        var claveOriginal = img.GetProperty("imagenClave").GetString()!;
        var ordenOriginal = img.GetProperty("orden").GetInt32();

        // Reemplazar con imagen de distinto tamaño
        var put = await Client.PutAsync($"{Productos}/{id}/images/{idImg}/archivo", FormularioArchivo(ProductosApiTests.Png(1200, 800)));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var json = await JsonAsync(put, HttpStatusCode.OK);
        var claveNueva = json.GetProperty("imagenClave").GetString()!;
        var ordenNuevo = json.GetProperty("orden").GetInt32();

        Assert.NotEqual(claveOriginal, claveNueva);
        Assert.Equal(ordenOriginal, ordenNuevo);
        Assert.Equal(1200, json.GetProperty("ancho").GetInt32());
        Assert.Equal(800, json.GetProperty("alto").GetInt32());
    }
}