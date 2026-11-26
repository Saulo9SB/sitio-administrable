using System.Net;
using System.Text.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>
/// API-031: aplicar los datos SAT de la categoría a sus productos (categoría principal) cuyo valor
/// coincide con el anterior. Vista previa sin cambios, transacción al confirmar y 409 si un
/// publicado quedaría incompleto.
/// </summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class CategoriasAplicarSatApiTests(PostgreSqlFixture db) : ProductosTestBase(db)
{
    private static readonly string[] SoloTasa = ["tasaIva"];

    private static string Literal(string? valor) => valor is null ? "NULL" : $"'{valor}'";

    private static string Literal(decimal? valor) =>
        valor is null ? "NULL" : valor.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Producto por SQL (rápido) con sus datos SAT, ligado a la categoría principal y, opcional, a una secundaria.</summary>
    private async Task<Guid> ProductoSatAsync(Guid principal, string? clave, string? objeto, decimal? tasa, Guid? secundaria = null)
    {
        var id = Guid.NewGuid();
        var slug = $"sat-{id:N}";
        await ExecCommittedAsync(
            "BEGIN;" +
            "INSERT INTO producto (id,nombre,slug,estado,clave_prod_serv,objeto_impuesto,tasa_iva,vender_en_linea,created_at,updated_at,updated_by) " +
            $"VALUES ('{id}','Prod {slug}','{slug}','borrador',{Literal(clave)},{Literal(objeto)},{Literal(tasa)},false,now(),now(),'qa');" +
            $"INSERT INTO producto_categoria (producto_id,categoria_id,es_principal) VALUES ('{id}','{principal}',true);" +
            (secundaria is { } s ? $"INSERT INTO producto_categoria (producto_id,categoria_id,es_principal) VALUES ('{id}','{s}',false);" : "") +
            "COMMIT;");
        return id;
    }

    /// <summary>"clave|objeto|tasa×100" ("-" = vacío).</summary>
    private Task<string> SatAsync(Guid producto) => ScalarAsync<string>(
        "SELECT coalesce(clave_prod_serv,'-') || '|' || coalesce(objeto_impuesto,'-') || '|' || coalesce((tasa_iva * 100)::int::text,'-') " +
        $"FROM producto WHERE id = '{producto}'");

    private async Task CambiarCategoriaAsync(Guid categoria, string? clave, string? objeto, decimal? tasa)
    {
        var actual = await JsonAsync(await Client.GetAsync($"{Admin}/categories/{categoria}"), HttpStatusCode.OK);
        await JsonAsync(await PutAsync($"{Admin}/categories/{categoria}", new
        {
            nombre = actual.GetProperty("nombre").GetString(), mostrarEnMenu = false, claveProdServSugerida = clave,
            unidadMedidaSugeridaId = actual.GetProperty("unidadMedidaSugeridaId").ValueKind == JsonValueKind.Null
                ? (Guid?)null : actual.GetProperty("unidadMedidaSugeridaId").GetGuid(),
            objetoImpuestoSugerido = objeto, tasaIvaSugerida = tasa,
        }), HttpStatusCode.OK);
    }

    private Task<HttpResponseMessage> AplicarAsync(Guid categoria, string[] campos, object anterior, bool confirmar) =>
        PostAsync($"{Admin}/categories/{categoria}/apply-sat", new { campos, anterior, confirmar });

    private static (int Clave, int Objeto, int Tasa, int Total) Conteo(JsonElement json) => (
        json.GetProperty("productos").GetProperty("claveProdServ").GetInt32(),
        json.GetProperty("productos").GetProperty("objetoImpuesto").GetInt32(),
        json.GetProperty("productos").GetProperty("tasaIva").GetInt32(),
        json.GetProperty("total").GetInt32());

    [Fact]
    public async Task Preview_changes_nothing_and_confirm_updates_only_products_with_the_previous_value()
    {
        var categoria = await CategoriaAsync("27111600", "PZA", "02", 0.16m);
        var otra = await CategoriaAsync();
        var igual = await ProductoSatAsync(categoria, "27111600", "02", 0.16m);
        var personalizado = await ProductoSatAsync(categoria, "31161500", "02", 0.08m);
        var vacio = await ProductoSatAsync(categoria, null, null, null);
        var soloSecundaria = await ProductoSatAsync(otra, "27111600", "02", 0.16m, secundaria: categoria);
        await CambiarCategoriaAsync(categoria, "43201500", "02", 0.08m);
        string[] campos = ["claveProdServ", "objetoImpuesto", "tasaIva"];
        var anterior = new { claveProdServ = "27111600", objetoImpuesto = "02", tasaIva = 0.16m };

        // Vista previa: cuenta sin tocar nada (el objeto 02 no cambió en la categoría: 0).
        var vista = await JsonAsync(await AplicarAsync(categoria, campos, anterior, confirmar: false), HttpStatusCode.OK);
        Assert.False(vista.GetProperty("aplicado").GetBoolean());
        Assert.Equal((1, 0, 1, 1), Conteo(vista));
        Assert.Equal("27111600|02|16", await SatAsync(igual));

        var aplicado = await JsonAsync(await AplicarAsync(categoria, campos, anterior, confirmar: true), HttpStatusCode.OK);
        Assert.True(aplicado.GetProperty("aplicado").GetBoolean());
        Assert.Equal((1, 0, 1, 1), Conteo(aplicado));
        Assert.Equal("43201500|02|8", await SatAsync(igual));
        // Valor personalizado, vacío o con la categoría solo como secundaria: no se modifica.
        Assert.Equal("31161500|02|8", await SatAsync(personalizado));
        Assert.Equal("-|-|-", await SatAsync(vacio));
        Assert.Equal("27111600|02|16", await SatAsync(soloSecundaria));

        // Repetir ya no encuentra productos con el valor anterior.
        Assert.Equal((0, 0, 0, 0), Conteo(await JsonAsync(await AplicarAsync(categoria, campos, anterior, confirmar: true), HttpStatusCode.OK)));
    }

    [Fact]
    public async Task Only_requested_fields_change()
    {
        var categoria = await CategoriaAsync("27111600", "PZA", "02", 0.16m);
        var producto = await ProductoSatAsync(categoria, "27111600", "02", 0.16m);
        await CambiarCategoriaAsync(categoria, "43201500", "02", 0.08m);

        var json = await JsonAsync(await AplicarAsync(categoria, ["tasaIva"],
            new { claveProdServ = "27111600", objetoImpuesto = "02", tasaIva = 0.16m }, confirmar: true), HttpStatusCode.OK);
        Assert.Equal((0, 0, 1, 1), Conteo(json));
        Assert.Equal("27111600|02|8", await SatAsync(producto));
    }

    [Fact]
    public async Task Empty_previous_value_fills_empty_fields_and_null_vat_means_exempt()
    {
        var categoria = await CategoriaAsync(null, objeto: null, tasa: null);
        var vacio = await ProductoSatAsync(categoria, null, null, null);
        var exento = await ProductoSatAsync(categoria, "31161500", "02", null);
        var conTasa = await ProductoSatAsync(categoria, "31161500", "02", 0m);
        await CambiarCategoriaAsync(categoria, "27111600", "02", 0.16m);

        var json = await JsonAsync(await AplicarAsync(categoria, ["claveProdServ", "objetoImpuesto", "tasaIva"],
            new { claveProdServ = (string?)null, objetoImpuesto = (string?)null, tasaIva = (decimal?)null }, confirmar: true), HttpStatusCode.OK);
        Assert.Equal((1, 1, 2, 2), Conteo(json));
        Assert.Equal("27111600|02|16", await SatAsync(vacio));
        Assert.Equal("31161500|02|16", await SatAsync(exento));
        Assert.Equal("31161500|02|0", await SatAsync(conTasa)); // tasa 0 no es exento
    }

    [Fact]
    public async Task Object_01_leaves_the_product_without_vat()
    {
        var categoria = await CategoriaAsync("27111600", "PZA", "02", 0.16m);
        var producto = await ProductoSatAsync(categoria, "27111600", "02", 0.16m);
        await CambiarCategoriaAsync(categoria, "27111600", "01", null);

        var json = await JsonAsync(await AplicarAsync(categoria, ["objetoImpuesto"],
            new { claveProdServ = "27111600", objetoImpuesto = "02", tasaIva = 0.16m }, confirmar: true), HttpStatusCode.OK);
        Assert.Equal((0, 1, 0, 1), Conteo(json));
        Assert.Equal("27111600|01|-", await SatAsync(producto));
    }

    [Fact]
    public async Task Published_product_cannot_be_left_incomplete_and_nothing_is_applied()
    {
        var categoria = await CategoriaAsync("27111600", "PZA", "02", 0.16m);
        var publicado = await PublicadoAsync(categoria);
        var borrador = await ProductoSatAsync(categoria, "27111600", "02", 0.16m);
        await CambiarCategoriaAsync(categoria, null, "02", 0.16m);
        var anterior = new { claveProdServ = "27111600", objetoImpuesto = "02", tasaIva = 0.16m };

        var vista = await JsonAsync(await AplicarAsync(categoria, ["claveProdServ"], anterior, confirmar: false), HttpStatusCode.OK);
        Assert.Equal((2, 0, 0, 2), Conteo(vista));

        await AssertConflictAsync(await AplicarAsync(categoria, ["claveProdServ"], anterior, confirmar: true), "producto_incompleto");
        // Todo o nada: tampoco cambió el borrador.
        Assert.Equal("27111600|02|16", await SatAsync(publicado));
        Assert.Equal("27111600|02|16", await SatAsync(borrador));
    }

    [Fact]
    public async Task Invalid_request_returns_400_and_unknown_category_404()
    {
        var categoria = await CategoriaAsync();
        var anterior = new { claveProdServ = "27111600", objetoImpuesto = "02", tasaIva = 0.16m };
        await AssertFieldErrorAsync(await AplicarAsync(categoria, [], anterior, true), "campos");
        await AssertFieldErrorAsync(await AplicarAsync(categoria, ["unidadMedida"], anterior, true), "campos");
        await AssertFieldErrorAsync(await AplicarAsync(categoria, ["tasaIva", "tasaIva"], anterior, true), "campos");
        await AssertFieldErrorAsync(await PostAsync($"{Admin}/categories/{categoria}/apply-sat", new { campos = SoloTasa, confirmar = true }), "anterior");
        await AssertFieldErrorAsync(await AplicarAsync(categoria, ["claveProdServ"], new { claveProdServ = "123" }, true), "anterior.claveProdServ");
        await AssertFieldErrorAsync(await AplicarAsync(categoria, ["objetoImpuesto"], new { objetoImpuesto = "04" }, true), "anterior.objetoImpuesto");
        await AssertFieldErrorAsync(await AplicarAsync(categoria, ["tasaIva"], new { tasaIva = 0.5m }, true), "anterior.tasaIva");
        Assert.Equal(HttpStatusCode.NotFound, (await AplicarAsync(Guid.NewGuid(), ["tasaIva"], anterior, true)).StatusCode);
    }
}
