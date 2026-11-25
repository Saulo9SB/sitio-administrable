using System.Net;
using System.Text.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-070 (marcas), API-011 (régimen capital), API-029 (unidades) y su rastro en audit_log (API-002).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class CatalogosApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Marcas = "/api/admin/marcas";
    private const string Regimenes = "/api/admin/catalogos/regimen-capital";
    private const string Unidades = "/api/admin/unidades-medida";

    private async Task<JsonElement> CrearMarcaAsync(string nombre, string? slug = null) =>
        await JsonAsync(await PostAsync(Marcas, new { nombre, slug }), HttpStatusCode.Created);

    // ---- API-070 ----

    [Fact]
    public async Task Creating_a_brand_generates_the_slug_from_the_name()
    {
        var nombre = Unico("Rosas del Bajío");
        var marca = await CrearMarcaAsync(nombre);

        Assert.Equal(nombre, marca.GetProperty("nombre").GetString());
        Assert.StartsWith("rosas-del-bajio-", marca.GetProperty("slug").GetString(), StringComparison.Ordinal);
        Assert.True(marca.GetProperty("activa").GetBoolean());
    }

    [Fact]
    public async Task Duplicate_brand_name_returns_409_marca_duplicada()
    {
        var nombre = Unico("Truper");
        await CrearMarcaAsync(nombre);
        await AssertConflictAsync(await PostAsync(Marcas, new { nombre = nombre.ToUpperInvariant(), slug = $"otro-{Guid.NewGuid():N}" }), "marca_duplicada");
    }

    [Fact]
    public async Task Invalid_slug_returns_400_on_slug() =>
        await AssertFieldErrorAsync(await PostAsync(Marcas, new { nombre = Unico("Marca"), slug = "Con Espacios" }), "slug");

    [Fact]
    public async Task Name_without_letters_needs_a_slug() =>
        await AssertFieldErrorAsync(await PostAsync(Marcas, new { nombre = "¡¡!!" }), "nombre");

    [Fact]
    public async Task Deactivated_brand_disappears_from_active_list_and_is_audited() => await InRollbackAsync(async sql =>
    {
        var marca = await CrearMarcaAsync(Unico("Pretul"));
        var id = marca.GetProperty("id").GetGuid();

        var json = await JsonAsync(await PatchAsync($"{Marcas}/{id}/estado", new { activo = false }), HttpStatusCode.OK);
        var activas = await JsonAsync(await Client.GetAsync($"{Marcas}?activa=true"), HttpStatusCode.OK);

        Assert.False(json.GetProperty("activa").GetBoolean());
        Assert.DoesNotContain(activas.EnumerateArray(), m => m.GetProperty("id").GetGuid() == id);
        Assert.Equal("alta,desactivacion", await sql.ScalarAsync<string>(
            $"SELECT string_agg(accion, ',' ORDER BY id) FROM audit_log WHERE entidad = 'marca' AND entidad_id = '{id}'"));
    });

    [Fact]
    public async Task Unknown_brand_returns_404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync($"{Marcas}/{Guid.NewGuid()}", new { nombre = "X" })).StatusCode);

    [Fact]
    public async Task Reordering_requires_every_brand() =>
        await AssertConflictAsync(await PutAsync($"{Marcas}/orden", new { ids = new[] { Guid.NewGuid() } }), "orden_incompleto");

    // ---- API-011 ----

    [Fact]
    public async Task Duplicate_capital_regime_returns_409() =>
        await AssertConflictAsync(await PostAsync(Regimenes, new { abreviatura = "s.a. DE c.v.", descripcion = "Otra" }), "regimen_capital_duplicado");

    [Fact]
    public async Task Capital_regime_can_be_created_edited_and_deactivated()
    {
        var abreviatura = Unico("S.A.S.");
        var creado = await JsonAsync(await PostAsync(Regimenes, new { abreviatura, descripcion = "Sociedad por Acciones Simplificada" }), HttpStatusCode.Created);
        var id = creado.GetProperty("id").GetGuid();

        var editado = await JsonAsync(await PutAsync($"{Regimenes}/{id}", new { abreviatura, descripcion = "Sociedad por Acciones Simplificada (SAS)" }), HttpStatusCode.OK);
        var inactivo = await JsonAsync(await PatchAsync($"{Regimenes}/{id}/estado", new { activo = false }), HttpStatusCode.OK);

        Assert.EndsWith("(SAS)", editado.GetProperty("descripcion").GetString(), StringComparison.Ordinal);
        Assert.False(inactivo.GetProperty("activo").GetBoolean());
    }

    [Fact]
    public async Task Blank_abbreviation_returns_400() =>
        await AssertFieldErrorAsync(await PostAsync(Regimenes, new { abreviatura = " ", descripcion = "Algo" }), "abreviatura");

    // ---- API-029 ----

    private static object Unidad(string clave, bool decimales = false, short dec = 0, decimal minimo = 1, decimal incremento = 1) => new
    {
        clave,
        nombre = $"Unidad {clave}",
        abreviatura = clave.ToLowerInvariant()[..Math.Min(clave.Length, 10)],
        claveUnidadSat = "H87",
        aceptaDecimales = decimales,
        decimales = dec,
        cantidadMinima = minimo,
        incremento,
    };

    private static string ClaveUnica() => "U" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

    [Fact]
    public async Task Unit_with_decimals_is_created()
    {
        var json = await JsonAsync(await PostAsync(Unidades, Unidad(ClaveUnica(), decimales: true, dec: 2, minimo: 0.25m, incremento: 0.25m)), HttpStatusCode.Created);
        Assert.Equal(2, json.GetProperty("decimales").GetInt16());
    }

    [Theory]
    [InlineData(false, 2, 1, 1, "decimales")]          // sin decimales con 2 decimales
    [InlineData(false, 0, 1.5, 1, "cantidadMinima")]   // sin decimales con mínimo fraccionario
    [InlineData(true, 1, 0.25, 0.5, "cantidadMinima")] // más decimales de los permitidos
    [InlineData(true, 4, 1, 1, "decimales")]           // más de 3
    public async Task Invalid_decimal_rules_return_400(bool acepta, short dec, decimal minimo, decimal incremento, string campo) =>
        await AssertFieldErrorAsync(await PostAsync(Unidades, Unidad(ClaveUnica(), acepta, dec, minimo, incremento)), campo);

    [Fact]
    public async Task Unit_used_by_a_published_product_cannot_be_deactivated()
    {
        var unidad = await JsonAsync(await PostAsync(Unidades, Unidad(ClaveUnica())), HttpStatusCode.Created);
        var id = unidad.GetProperty("id").GetGuid();
        var slug = $"p-{Guid.NewGuid():N}";
        await ExecCommittedAsync(
            "BEGIN;" +
            "INSERT INTO categoria (id,nombre,slug,orden,activa,mostrar_en_menu,created_at,updated_at,updated_by) " +
            $"VALUES (md5('{slug}')::uuid,'Cat {slug}','c-{slug}',1,true,false,now(),now(),'prueba');" +
            "INSERT INTO producto (id,nombre,slug,estado,precio,clave_prod_serv,unidad_medida_id,objeto_impuesto,tasa_iva,vender_en_linea,created_at,updated_at,updated_by) " +
            $"VALUES (md5('p{slug}')::uuid,'Prod {slug}','{slug}','publicado',10,'27111600','{id}','02',0.16,true,now(),now(),'prueba');" +
            $"INSERT INTO producto_categoria (producto_id,categoria_id,es_principal) VALUES (md5('p{slug}')::uuid, md5('{slug}')::uuid, true);" +
            "COMMIT;");

        await AssertConflictAsync(await PatchAsync($"{Unidades}/{id}/estatus", new { activo = false }), "unidad_en_uso");
    }

    [Fact]
    public async Task Unused_unit_can_be_deactivated()
    {
        var unidad = await JsonAsync(await PostAsync(Unidades, Unidad(ClaveUnica())), HttpStatusCode.Created);
        var json = await JsonAsync(await PatchAsync($"{Unidades}/{unidad.GetProperty("id").GetGuid()}/estatus", new { activo = false }), HttpStatusCode.OK);
        Assert.False(json.GetProperty("activa").GetBoolean());
    }
}
