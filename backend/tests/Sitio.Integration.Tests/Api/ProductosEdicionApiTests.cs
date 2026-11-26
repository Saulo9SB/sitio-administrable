using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Infrastructure.Almacenamiento;
using Sitio.Integration.Tests.Database;
using static Sitio.Integration.Tests.Api.ProductosApiTests;

namespace Sitio.Integration.Tests.Api;

/// <summary>Ayudas comunes de las pruebas de producto (API-033 a API-035 y API-037).</summary>
public abstract class ProductosTestBase(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    protected const string Admin = "/api/admin";
    protected const string Productos = $"{Admin}/products";

    /// <summary>EAN-13 al azar con dígito verificador válido (para no chocar con otras pruebas).</summary>
    protected static string Ean13()
    {
        var datos = string.Concat(Enumerable.Range(0, 12).Select(_ => Random.Shared.Next(10)));
        var suma = datos.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return datos + ((10 - (suma % 10)) % 10);
    }

    protected async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new Npgsql.NpgsqlConnection(Db.ConnectionString);
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    protected Task<Guid> UnidadAsync(string clave) => ScalarAsync<Guid>($"SELECT id FROM unidad_medida WHERE clave = '{clave}'");

    /// <summary>Alta rápida (API-032): borrador con imagen principal. Devuelve id, SKU e imagen.</summary>
    protected async Task<(Guid Id, string Sku, string Imagen)> ProductoAsync(string? nombre = null)
    {
        var json = await JsonAsync(await Client.PostAsync(Productos, Formulario(nombre ?? Unico("Producto"), Png(1000, 1000))), HttpStatusCode.Created);
        return (json.GetProperty("id").GetGuid(), json.GetProperty("sku").GetString()!, json.GetProperty("imagenPrincipal").GetString()!);
    }

    protected async Task<Guid> CategoriaAsync(string? clave = "27111600", string unidad = "PZA", string? objeto = "02", decimal? tasa = 0.16m)
    {
        var json = await JsonAsync(await PostAsync($"{Admin}/categories", new
        {
            nombre = Unico("Cat"), mostrarEnMenu = false, claveProdServSugerida = clave,
            unidadMedidaSugeridaId = clave is null ? (Guid?)null : await UnidadAsync(unidad), objetoImpuestoSugerido = objeto, tasaIvaSugerida = tasa,
        }), HttpStatusCode.Created);
        return json.GetProperty("id").GetGuid();
    }

    protected async Task<Guid> MarcaAsync()
    {
        var json = await JsonAsync(await PostAsync($"{Admin}/marcas", new { nombre = Unico("Marca") }), HttpStatusCode.Created);
        return json.GetProperty("id").GetGuid();
    }

    /// <summary>Cuerpo del PUT con todos los datos para publicar; cada prueba cambia lo que necesita.</summary>
    protected async Task<Dictionary<string, object?>> CompletoAsync(string nombre, Guid categoria, params Guid[] marcas) => new()
    {
        ["nombre"] = nombre,
        ["descripcionCorta"] = "Corta",
        ["descripcion"] = "Descripción larga",
        ["precio"] = 199.90m,
        ["claveProdServ"] = "27111600",
        ["unidadMedidaId"] = await UnidadAsync("PZA"),
        ["objetoImpuesto"] = "02",
        ["tasaIva"] = 0.16m,
        ["venderEnLinea"] = true,
        ["categoriaIds"] = new[] { categoria },
        ["categoriaPrincipalId"] = categoria,
        ["marcaIds"] = marcas,
    };

    /// <summary>Producto publicado y completo en <paramref name="categoria"/>.</summary>
    protected async Task<Guid> PublicadoAsync(Guid categoria, params Guid[] marcas)
    {
        var nombre = Unico("Publicado");
        var (id, _, _) = await ProductoAsync(nombre);
        await JsonAsync(await PutAsync($"{Productos}/{id}", await CompletoAsync(nombre, categoria, marcas)), HttpStatusCode.OK);
        await JsonAsync(await Client.PostAsync($"{Productos}/{id}/publish", null), HttpStatusCode.OK);
        return id;
    }

    protected static string[] Faltantes(JsonElement json) =>
        [.. json.GetProperty("faltantes").EnumerateArray().Select(f => f.GetString()!)];

    protected static async Task<string[]> AssertIncompletoAsync(HttpResponseMessage response)
    {
        var json = await JsonAsync(response, HttpStatusCode.Conflict);
        Assert.Equal("producto_incompleto", json.GetProperty("code").GetString());
        return Faltantes(json);
    }
}

/// <summary>
/// API-033 (detalle y edición con categorías, marcas, sugerencias SAT y código de barras), API-034
/// (publicar con lista de faltantes) y API-035 (desactivar, reactivar y descartar borradores).
/// </summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class ProductosEdicionApiTests(PostgreSqlFixture db) : ProductosTestBase(db)
{
    private string RaizAlmacenamiento() => Path.GetFullPath(Factory.Services.GetRequiredService<OpcionesAlmacenamiento>().RutaLocal);

    private bool AlgunaVarianteExiste(string clave) =>
        ProcesadorImagenes.Anchos.Any(a => File.Exists(Path.Combine(RaizAlmacenamiento(), clave.Replace('/', Path.DirectorySeparatorChar), $"{a}.webp")));

    // ---------------- API-033 ----------------

    [Fact]
    public async Task Put_saves_fields_categories_and_brands_and_get_returns_the_detail()
    {
        var (id, sku, imagen) = await ProductoAsync();
        var principal = await CategoriaAsync();
        var otra = await CategoriaAsync();
        var (marca1, marca2) = (await MarcaAsync(), await MarcaAsync());
        var nombre = Unico("Taladro");
        var codigo = Ean13();
        var cuerpo = await CompletoAsync(nombre, principal, marca2, marca1);
        cuerpo["categoriaIds"] = new[] { otra, principal };
        cuerpo["codigoBarras"] = codigo;

        var put = await JsonAsync(await PutAsync($"{Productos}/{id}", cuerpo), HttpStatusCode.OK);
        Assert.Equal(nombre, put.GetProperty("nombre").GetString());
        Assert.NotEqual(default, put.GetProperty("modificado").GetProperty("updatedAt").GetDateTime());

        var detalle = await JsonAsync(await Client.GetAsync($"{Productos}/{id}"), HttpStatusCode.OK);
        Assert.Equal(sku, detalle.GetProperty("sku").GetString());
        Assert.Equal("borrador", detalle.GetProperty("estado").GetString());
        Assert.Equal(codigo, detalle.GetProperty("codigoBarras").GetString());
        Assert.Equal(199.90m, detalle.GetProperty("precio").GetDecimal());
        Assert.True(detalle.GetProperty("venderEnLinea").GetBoolean());
        var categorias = detalle.GetProperty("categorias").EnumerateArray().ToList();
        Assert.Equal(2, categorias.Count);
        Assert.Equal(principal, categorias.Single(c => c.GetProperty("esPrincipal").GetBoolean()).GetProperty("id").GetGuid());
        Assert.Equal([marca2, marca1], detalle.GetProperty("marcas").EnumerateArray().Select(m => m.GetProperty("id").GetGuid()));
        Assert.Equal(imagen, detalle.GetProperty("imagenes")[0].GetProperty("imagenClave").GetString());
        Assert.Empty(Faltantes(detalle));

        // Cambiar la principal, quitar una categoría y una marca, y reordenar.
        cuerpo["categoriaIds"] = new[] { otra };
        cuerpo["categoriaPrincipalId"] = otra;
        cuerpo["marcaIds"] = new[] { marca1 };
        detalle = await JsonAsync(await PutAsync($"{Productos}/{id}", cuerpo), HttpStatusCode.OK);
        Assert.Equal(otra, detalle.GetProperty("categorias").EnumerateArray().Single().GetProperty("id").GetGuid());
        Assert.True(detalle.GetProperty("categorias")[0].GetProperty("esPrincipal").GetBoolean());
        Assert.Equal(1, detalle.GetProperty("marcas").EnumerateArray().Single().GetProperty("orden").GetInt32());
    }

    [Fact]
    public async Task Changing_the_main_category_copies_sat_suggestions_only_to_empty_fields()
    {
        var (id, _, _) = await ProductoAsync();
        var herramientas = await CategoriaAsync("27111600", "PZA", "02", 0.16m);
        var cables = await CategoriaAsync("26121500", "MT", "02", 0.08m);
        var kg = await UnidadAsync("KG");
        var cuerpo = await CompletoAsync(Unico("Sat"), herramientas);
        cuerpo["claveProdServ"] = null;
        cuerpo["unidadMedidaId"] = kg;
        cuerpo["objetoImpuesto"] = null;
        cuerpo["tasaIva"] = null;

        var json = await JsonAsync(await PutAsync($"{Productos}/{id}", cuerpo), HttpStatusCode.OK);
        Assert.Equal("27111600", json.GetProperty("claveProdServ").GetString());
        Assert.Equal(kg, json.GetProperty("unidadMedidaId").GetGuid()); // ya tenía unidad: no se toca
        Assert.Equal("02", json.GetProperty("objetoImpuesto").GetString());
        Assert.Equal(0.16m, json.GetProperty("tasaIva").GetDecimal());

        // Misma principal: no se sugiere nada aunque el campo llegue vacío.
        cuerpo["claveProdServ"] = null;
        json = await JsonAsync(await PutAsync($"{Productos}/{id}", cuerpo), HttpStatusCode.OK);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("claveProdServ").ValueKind);

        // Nueva principal con la clave ya capturada: se conserva la del producto y solo se llena lo vacío.
        cuerpo["categoriaIds"] = new[] { herramientas, cables };
        cuerpo["categoriaPrincipalId"] = cables;
        cuerpo["claveProdServ"] = "43201500";
        cuerpo["objetoImpuesto"] = "02";
        cuerpo["tasaIva"] = 0.16m;
        json = await JsonAsync(await PutAsync($"{Productos}/{id}", cuerpo), HttpStatusCode.OK);
        Assert.Equal("43201500", json.GetProperty("claveProdServ").GetString());
        Assert.Equal(kg, json.GetProperty("unidadMedidaId").GetGuid());
        Assert.Equal(0.16m, json.GetProperty("tasaIva").GetDecimal());
    }

    [Fact]
    public async Task Put_validates_the_barcode_check_digit_and_uniqueness()
    {
        var categoria = await CategoriaAsync();
        var (otro, _, _) = await ProductoAsync();
        var codigo = Ean13();
        var cuerpoOtro = await CompletoAsync(Unico("Otro"), categoria);
        cuerpoOtro["codigoBarras"] = codigo;
        await JsonAsync(await PutAsync($"{Productos}/{otro}", cuerpoOtro), HttpStatusCode.OK);

        var (id, _, _) = await ProductoAsync();
        var cuerpo = await CompletoAsync(Unico("Barras"), categoria);
        var malo = codigo[..12] + (char)('0' + ((codigo[12] - '0' + 1) % 10));
        foreach (var invalido in new[] { malo, "12345", "75012345678AB" })
        {
            cuerpo["codigoBarras"] = invalido;
            await AssertFieldErrorAsync(await PutAsync($"{Productos}/{id}", cuerpo), "codigoBarras");
        }

        cuerpo["codigoBarras"] = codigo;
        await AssertConflictAsync(await PutAsync($"{Productos}/{id}", cuerpo), "codigo_barras_duplicado");

        // UPC-A y EAN-8 válidos se aceptan; vacío = sin código.
        cuerpo["codigoBarras"] = "036000291452";
        await JsonAsync(await PutAsync($"{Productos}/{id}", cuerpo), HttpStatusCode.OK);
        cuerpo["codigoBarras"] = "  ";
        var json = await JsonAsync(await PutAsync($"{Productos}/{id}", cuerpo), HttpStatusCode.OK);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("codigoBarras").ValueKind);
    }

    [Fact]
    public async Task Put_rejects_invalid_categories_brands_and_catalogs()
    {
        var (id, _, _) = await ProductoAsync();
        var categoria = await CategoriaAsync();
        var inactiva = await CategoriaAsync();
        await JsonAsync(await PatchAsync($"{Admin}/categories/{inactiva}/estado", new { activo = false }), HttpStatusCode.OK);
        var marcaInactiva = await MarcaAsync();
        await JsonAsync(await PatchAsync($"{Admin}/marcas/{marcaInactiva}/estado", new { activo = false }), HttpStatusCode.OK);

        async Task Rechaza(string campo, Action<Dictionary<string, object?>> cambio)
        {
            var cuerpo = await CompletoAsync(Unico("Invalido"), categoria);
            cambio(cuerpo);
            await AssertFieldErrorAsync(await PutAsync($"{Productos}/{id}", cuerpo), campo);
        }

        await Rechaza("categoriaIds", c => c["categoriaIds"] = Array.Empty<Guid>());
        await Rechaza("categoriaPrincipalId", c => c["categoriaPrincipalId"] = Guid.NewGuid());
        await Rechaza("categoriaIds", c => c["categoriaIds"] = new[] { categoria, Guid.NewGuid() });
        await Rechaza("categoriaIds", c => c["categoriaIds"] = new[] { categoria, inactiva });
        await Rechaza("marcaIds", c => c["marcaIds"] = new[] { marcaInactiva });
        await Rechaza("marcaIds", c => c["marcaIds"] = new[] { Guid.NewGuid() });
        await Rechaza("claveProdServ", c => c["claveProdServ"] = "99999999");
        await Rechaza("claveProdServ", c => c["claveProdServ"] = "01010101");
        await Rechaza("unidadMedidaId", c => c["unidadMedidaId"] = Guid.NewGuid());
        await Rechaza("precio", c => c["precio"] = 0m);
        await Rechaza("precio", c => c["precio"] = 10.555m);
        await Rechaza("tasaIva", c => c["tasaIva"] = 0.10m);
        await Rechaza("tasaIva", c => c["objetoImpuesto"] = "01");
        await Rechaza("nombre", c => c["nombre"] = " ");

        await Assert404Async(await PutAsync($"{Productos}/{Guid.NewGuid()}", await CompletoAsync(Unico("X"), categoria)));
        await Assert404Async(await Client.GetAsync($"{Productos}/{Guid.NewGuid()}"));
    }

    [Fact]
    public async Task Editing_a_published_product_cannot_leave_it_incomplete()
    {
        var categoria = await CategoriaAsync();
        var id = await PublicadoAsync(categoria);
        var nombre = (await JsonAsync(await Client.GetAsync($"{Productos}/{id}"), HttpStatusCode.OK)).GetProperty("nombre").GetString()!;
        var cuerpo = await CompletoAsync(nombre, categoria);
        cuerpo["precio"] = null;
        cuerpo["objetoImpuesto"] = null;

        Assert.Equal(["precio", "objetoImpuesto"], await AssertIncompletoAsync(await PutAsync($"{Productos}/{id}", cuerpo)));
        var detalle = await JsonAsync(await Client.GetAsync($"{Productos}/{id}"), HttpStatusCode.OK);
        Assert.Equal(199.90m, detalle.GetProperty("precio").GetDecimal());

        // Completo sí se edita y sigue publicado.
        cuerpo = await CompletoAsync(nombre, categoria);
        cuerpo["precio"] = 250m;
        var json = await JsonAsync(await PutAsync($"{Productos}/{id}", cuerpo), HttpStatusCode.OK);
        Assert.Equal("publicado", json.GetProperty("estado").GetString());
        Assert.Equal(250m, json.GetProperty("precio").GetDecimal());
    }

    // ---------------- API-034 ----------------

    [Fact]
    public async Task Publish_requires_a_complete_product_and_lists_what_is_missing()
    {
        var (id, _, _) = await ProductoAsync();
        Assert.Equal(["precio", "categoriaPrincipal", "claveProdServ", "unidadMedida", "objetoImpuesto"],
            await AssertIncompletoAsync(await Client.PostAsync($"{Productos}/{id}/publish", null)));
        Assert.Equal("borrador", (await JsonAsync(await Client.GetAsync($"{Productos}/{id}"), HttpStatusCode.OK)).GetProperty("estado").GetString());

        var categoria = await CategoriaAsync();
        var cuerpo = await CompletoAsync(Unico("Publicar"), categoria);
        cuerpo["precio"] = null;
        await JsonAsync(await PutAsync($"{Productos}/{id}", cuerpo), HttpStatusCode.OK);
        Assert.Equal(["precio"], await AssertIncompletoAsync(await Client.PostAsync($"{Productos}/{id}/publish", null)));

        cuerpo["precio"] = 10m;
        cuerpo["tasaIva"] = null; // exento: no es faltante
        await JsonAsync(await PutAsync($"{Productos}/{id}", cuerpo), HttpStatusCode.OK);
        var json = await JsonAsync(await Client.PostAsync($"{Productos}/{id}/publish", null), HttpStatusCode.OK);
        Assert.Equal("publicado", json.GetProperty("estado").GetString());
        var publicado = json.GetProperty("publishedAt").GetDateTime();

        // Publicar de nuevo no cambia nada.
        json = await JsonAsync(await Client.PostAsync($"{Productos}/{id}/publish", null), HttpStatusCode.OK);
        Assert.Equal(publicado, json.GetProperty("publishedAt").GetDateTime());
        await Assert404Async(await Client.PostAsync($"{Productos}/{Guid.NewGuid()}/publish", null));
    }

    [Fact]
    public async Task An_inactive_main_category_or_missing_main_image_counts_as_missing()
    {
        var (id, _, _) = await ProductoAsync();
        var categoria = await CategoriaAsync();
        await JsonAsync(await PutAsync($"{Productos}/{id}", await CompletoAsync(Unico("Inactiva"), categoria)), HttpStatusCode.OK);
        await JsonAsync(await PatchAsync($"{Admin}/categories/{categoria}/estado", new { activo = false }), HttpStatusCode.OK);

        Assert.Equal(["categoriaPrincipal"], await AssertIncompletoAsync(await Client.PostAsync($"{Productos}/{id}/publish", null)));
        var detalle = await JsonAsync(await Client.GetAsync($"{Productos}/{id}"), HttpStatusCode.OK);
        Assert.Equal(["categoriaPrincipal"], Faltantes(detalle));

        var (sinImagen, _, _) = await ProductoAsync();
        await JsonAsync(await PutAsync($"{Productos}/{sinImagen}", await CompletoAsync(Unico("SinFoto"), await CategoriaAsync())), HttpStatusCode.OK);
        await ExecCommittedAsync($"DELETE FROM producto_imagen WHERE producto_id = '{sinImagen}'");
        Assert.Equal(["imagenPrincipal"], await AssertIncompletoAsync(await Client.PostAsync($"{Productos}/{sinImagen}/publish", null)));
    }

    // ---------------- API-035 ----------------

    [Fact]
    public async Task Deactivate_and_activate_change_the_state_and_activate_requires_a_complete_product()
    {
        var categoria = await CategoriaAsync();
        var id = await PublicadoAsync(categoria);

        var json = await JsonAsync(await Client.PostAsync($"{Productos}/{id}/deactivate", null), HttpStatusCode.OK);
        Assert.Equal("inactivo", json.GetProperty("estado").GetString());
        await JsonAsync(await Client.PostAsync($"{Productos}/{id}/deactivate", null), HttpStatusCode.OK);
        await AssertConflictAsync(await Client.PostAsync($"{Productos}/{id}/publish", null), "producto_inactivo");

        json = await JsonAsync(await Client.PostAsync($"{Productos}/{id}/activate", null), HttpStatusCode.OK);
        Assert.Equal("publicado", json.GetProperty("estado").GetString());

        // Inactivo e incompleto: no vuelve a publicarse.
        await JsonAsync(await Client.PostAsync($"{Productos}/{id}/deactivate", null), HttpStatusCode.OK);
        await ExecCommittedAsync($"UPDATE producto SET precio = NULL WHERE id = '{id}'");
        Assert.Equal(["precio"], await AssertIncompletoAsync(await Client.PostAsync($"{Productos}/{id}/activate", null)));
        Assert.Equal("inactivo", (await JsonAsync(await Client.GetAsync($"{Productos}/{id}"), HttpStatusCode.OK)).GetProperty("estado").GetString());

        var (borrador, _, _) = await ProductoAsync();
        await AssertConflictAsync(await Client.PostAsync($"{Productos}/{borrador}/activate", null), "producto_borrador");
        json = await JsonAsync(await Client.PostAsync($"{Productos}/{borrador}/deactivate", null), HttpStatusCode.OK);
        Assert.Equal("inactivo", json.GetProperty("estado").GetString());
        await Assert404Async(await Client.PostAsync($"{Productos}/{Guid.NewGuid()}/deactivate", null));
        await Assert404Async(await Client.PostAsync($"{Productos}/{Guid.NewGuid()}/activate", null));
    }

    [Fact]
    public async Task Delete_discards_a_draft_with_its_images_and_files()
    {
        var (id, _, imagen) = await ProductoAsync();
        var segunda = await JsonAsync(await Client.PostAsync($"{Productos}/{id}/images", FormularioImagen()), HttpStatusCode.Created);
        var claveSegunda = segunda.GetProperty("imagenClave").GetString()!;
        await JsonAsync(await PutAsync($"{Productos}/{id}", await CompletoAsync(Unico("Descartar"), await CategoriaAsync(), await MarcaAsync())), HttpStatusCode.OK);
        Assert.True(AlgunaVarianteExiste(imagen));
        Assert.True(AlgunaVarianteExiste(claveSegunda));

        var r = await Client.DeleteAsync($"{Productos}/{id}");
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        await Assert404Async(await Client.GetAsync($"{Productos}/{id}"));
        Assert.Equal(0L, await ScalarAsync<long>($"SELECT count(*) FROM producto_imagen WHERE producto_id = '{id}'"));
        Assert.False(AlgunaVarianteExiste(imagen));
        Assert.False(AlgunaVarianteExiste(claveSegunda));
        await Assert404Async(await Client.DeleteAsync($"{Productos}/{id}"));
    }

    [Fact]
    public async Task Delete_rejects_products_that_are_not_drafts_or_have_orders()
    {
        var categoria = await CategoriaAsync();
        var publicado = await PublicadoAsync(categoria);
        await AssertConflictAsync(await Client.DeleteAsync($"{Productos}/{publicado}"), "solo_borrador");
        await JsonAsync(await Client.PostAsync($"{Productos}/{publicado}/deactivate", null), HttpStatusCode.OK);
        await AssertConflictAsync(await Client.DeleteAsync($"{Productos}/{publicado}"), "solo_borrador");

        // Borrador con una línea de pedido (p. ej. publicado, vendido y luego devuelto a borrador por SQL).
        var (borrador, imagen) = await BorradorConPedidoAsync();
        await AssertConflictAsync(await Client.DeleteAsync($"{Productos}/{borrador}"), "producto_con_pedidos");
        await JsonAsync(await Client.GetAsync($"{Productos}/{borrador}"), HttpStatusCode.OK);
        Assert.True(AlgunaVarianteExiste(imagen));
    }

    private async Task<(Guid Producto, string Imagen)> BorradorConPedidoAsync()
    {
        var (id, sku, imagen) = await ProductoAsync();
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var letras = new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]);
        var empresa = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = "P" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), razonSocial = "EMPRESA PRODUCTOS", tipoPersona = "moral",
            rfc = letras + FechaHomoclaveRfc(), regimenFiscal = "601", regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        var sucursal = await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa.GetProperty("id").GetGuid()}/sucursales",
            new { abreviatura = "PED", nombre = "Pedidos " + Guid.NewGuid().ToString("N")[..4] }), HttpStatusCode.Created);
        var clave = Guid.NewGuid().ToString("N");
        await ExecCommittedAsync(
            "INSERT INTO pedido (id, sucursal_id, cliente_nombre, cliente_telefono, tipo_entrega, metodo_pago, estado_pago, requiere_factura, " +
            "subtotal, envio, total, created_at, updated_at, updated_by) " +
            $"VALUES (md5('pedido:{clave}')::uuid, '{sucursal.GetProperty("id").GetGuid()}', 'Cliente {clave}', '4771234567', 'recoger', 'efectivo_mostrador', 'pendiente', false, " +
            "100, 0, 100, now(), now(), 'qa');" +
            "INSERT INTO linea_pedido (id, pedido_id, producto_id, nombre, sku, unidad, clave_prod_serv, precio_unitario, cantidad, subtotal) " +
            $"VALUES (md5('linea:{clave}')::uuid, md5('pedido:{clave}')::uuid, '{id}', 'Producto vendido', '{sku}', 'PZA', '27111600', 100, 1, 100);");
        return (id, imagen);
    }

    private static MultipartFormDataContent FormularioImagen()
    {
        var form = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Png(900, 900));
        archivo.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        form.Add(archivo, "archivo", "foto.png");
        form.Add(new StringContent("Foto adicional"), "alt");
        return form;
    }

    private static async Task Assert404Async(HttpResponseMessage response) =>
        await JsonAsync(response, HttpStatusCode.NotFound);
}
