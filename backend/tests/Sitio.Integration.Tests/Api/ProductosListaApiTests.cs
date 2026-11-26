using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>
/// API-037: lista de productos con búsqueda (nombre sin acentos, SKU, código de barras), filtros
/// combinables, paginado y existencias de la sucursal del usuario.
/// </summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class ProductosListaApiTests(PostgreSqlFixture db) : ProductosTestBase(db)
{
    private static Guid[] Ids(JsonElement pagina) =>
        [.. pagina.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid())];

    private static async Task<JsonElement> ListaAsync(HttpClient http, string consulta) =>
        await JsonAsync(await http.GetAsync($"{Productos}?{consulta}"), HttpStatusCode.OK);

    [Fact]
    public async Task Search_finds_by_name_without_accents_sku_or_barcode()
    {
        var marca = Guid.NewGuid().ToString("N")[..6];
        var (id, sku, _) = await ProductoAsync($"Pinzas Ácidas Ñandú {marca}");
        var codigo = Ean13();
        var cuerpo = await CompletoAsync($"Pinzas Ácidas Ñandú {marca}", await CategoriaAsync());
        cuerpo["codigoBarras"] = codigo;
        await JsonAsync(await PutAsync($"{Productos}/{id}", cuerpo), HttpStatusCode.OK);

        Assert.Equal([id], Ids(await ListaAsync(Client, $"q=acidas%20nandu%20{marca}")));
        Assert.Equal([id], Ids(await ListaAsync(Client, $"q={sku.ToLowerInvariant()}")));
        Assert.Equal([id], Ids(await ListaAsync(Client, $"q={codigo}")));
        Assert.Empty(Ids(await ListaAsync(Client, $"q=martillo%20{marca}")));

        var item = (await ListaAsync(Client, $"q={codigo}")).GetProperty("items")[0];
        Assert.Equal(sku, item.GetProperty("sku").GetString());
        Assert.Equal("borrador", item.GetProperty("estado").GetString());
        Assert.False(string.IsNullOrEmpty(item.GetProperty("imagenPrincipal").GetString()));
        Assert.False(string.IsNullOrEmpty(item.GetProperty("categoriaPrincipal").GetString()));
        Assert.Empty(item.GetProperty("faltantes").EnumerateArray());
    }

    [Fact]
    public async Task Filters_combine_and_results_are_paginated()
    {
        // Sin sugerencias SAT: así la unidad vacía se queda vacía.
        var categoria = await CategoriaAsync(clave: null, objeto: null, tasa: null);
        var marca = await MarcaAsync();
        var publicado = await PublicadoAsync(categoria, marca);

        var (conMarca, _, _) = await ProductoAsync();
        var cuerpo = await CompletoAsync(Unico("Con marca"), categoria, marca);
        cuerpo["precio"] = null;
        await JsonAsync(await PutAsync($"{Productos}/{conMarca}", cuerpo), HttpStatusCode.OK);

        var (sinMarca, _, _) = await ProductoAsync();
        cuerpo = await CompletoAsync(Unico("Sin marca"), categoria);
        cuerpo["precio"] = null;
        cuerpo["claveProdServ"] = "31161500";
        cuerpo["unidadMedidaId"] = null;
        await JsonAsync(await PutAsync($"{Productos}/{sinMarca}", cuerpo), HttpStatusCode.OK);

        var todos = await ListaAsync(Client, $"categoria={categoria}");
        Assert.Equal(3, todos.GetProperty("total").GetInt32());
        Assert.Equal(new[] { conMarca, publicado, sinMarca }.Order(), Ids(todos).Order());
        Assert.Equal(new[] { conMarca, publicado }.Order(), Ids(await ListaAsync(Client, $"categoria={categoria}&marca={marca}")).Order());
        Assert.Equal([publicado], Ids(await ListaAsync(Client, $"categoria={categoria}&estado=publicado")));
        Assert.Equal(new[] { conMarca, sinMarca }.Order(), Ids(await ListaAsync(Client, $"categoria={categoria}&falta=precio")).Order());
        Assert.Equal([conMarca], Ids(await ListaAsync(Client, $"categoria={categoria}&marca={marca}&falta=precio&estado=borrador")));
        Assert.Equal([sinMarca], Ids(await ListaAsync(Client, $"categoria={categoria}&falta=unidadMedida")));
        Assert.Empty(Ids(await ListaAsync(Client, $"categoria={categoria}&marca={marca}&falta=precio&estado=publicado")));

        var faltantes = (await ListaAsync(Client, $"categoria={categoria}&falta=unidadMedida")).GetProperty("items")[0].GetProperty("faltantes");
        Assert.Equal(["precio", "unidadMedida"], faltantes.EnumerateArray().Select(f => f.GetString()));

        // Paginado: ordenado por nombre; la segunda página de 2 tiene el tercero.
        var pagina2 = await ListaAsync(Client, $"categoria={categoria}&tamano=2&pagina=2");
        Assert.Equal(3, pagina2.GetProperty("total").GetInt32());
        Assert.Equal(2, pagina2.GetProperty("numeroPagina").GetInt32());
        Assert.Equal(2, pagina2.GetProperty("tamano").GetInt32());
        Assert.Single(Ids(pagina2));
        var nombres = todos.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("nombre").GetString()!).ToList();
        Assert.Equal(nombres.Order(StringComparer.Ordinal), nombres);
    }

    [Fact]
    public async Task Unknown_state_or_missing_field_returns_400()
    {
        await AssertFieldErrorAsync(await Client.GetAsync($"{Productos}?estado=vendido"), "estado");
        await AssertFieldErrorAsync(await Client.GetAsync($"{Productos}?falta=color"), "falta");
    }

    [Fact]
    public async Task Out_of_stock_and_low_stock_use_the_users_branch_and_the_admin_sees_the_total()
    {
        var centro = await SucursalAsync("CEN");
        var norte = await SucursalAsync("NOR");
        var categoria = await CategoriaAsync();
        var soloNorte = await EnCategoriaAsync(categoria);
        var pocasCentro = await EnCategoriaAsync(categoria);
        var sinExistencias = await EnCategoriaAsync(categoria);
        await ExecCommittedAsync(
            $"SELECT fn_aplicar_movimiento('{soloNorte}', {A01(norte)}, 'entrada', 9, NULL, 'qa');" +
            $"SELECT fn_aplicar_movimiento('{pocasCentro}', {A01(centro)}, 'entrada', 2, NULL, 'qa');" +
            $"SELECT fn_aplicar_movimiento('{pocasCentro}', {A01(norte)}, 'entrada', 20, NULL, 'qa');" +
            $"UPDATE existencia SET minimo = 5 WHERE producto_id = '{pocasCentro}' AND almacen_id = {A01(centro)};");

        // Administrador (sin sucursal): total de todas las sucursales.
        Assert.Equal([sinExistencias], Ids(await ListaAsync(Client, $"categoria={categoria}&agotado=true")));
        Assert.Equal(new[] { soloNorte, pocasCentro }.Order(), Ids(await ListaAsync(Client, $"categoria={categoria}&agotado=false")).Order());
        Assert.Empty(Ids(await ListaAsync(Client, $"categoria={categoria}&pocas=true"))); // 22 > 5
        var total = (await ListaAsync(Client, $"categoria={categoria}&q={await SkuAsync(pocasCentro)}")).GetProperty("items")[0];
        Assert.Equal(22m, total.GetProperty("disponible").GetDecimal());

        // Usuario de CENTRO: solo sus almacenes.
        var correo = $"lst{Guid.NewGuid():N}"[..12] + "@sitio.test";
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: false, sucursalId: centro);
        await ExecCommittedAsync($"UPDATE usuario SET rol_id = md5('rol:almacenista')::uuid WHERE email = '{correo}'");
        using var almacenista = ClienteAnonimo(Factory);
        UsarTokenCsrf(almacenista, await almacenista.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin }));

        Assert.Equal(new[] { soloNorte, sinExistencias }.Order(), Ids(await ListaAsync(almacenista, $"categoria={categoria}&agotado=true")).Order());
        Assert.Equal([pocasCentro], Ids(await ListaAsync(almacenista, $"categoria={categoria}&pocas=true")));
        Assert.Equal([pocasCentro], Ids(await ListaAsync(almacenista, $"categoria={categoria}&agotado=false&pocas=true")));
        var propio = (await ListaAsync(almacenista, $"categoria={categoria}&pocas=true")).GetProperty("items")[0];
        Assert.Equal(2m, propio.GetProperty("disponible").GetDecimal());
    }

    private static string A01(Guid sucursal) => $"(SELECT id FROM almacen WHERE sucursal_id = '{sucursal}' AND codigo = 'A01')";

    private async Task<Guid> EnCategoriaAsync(Guid categoria)
    {
        var nombre = Unico("Existencias");
        var (id, _, _) = await ProductoAsync(nombre);
        await JsonAsync(await PutAsync($"{Productos}/{id}", await CompletoAsync(nombre, categoria)), HttpStatusCode.OK);
        return id;
    }

    private Task<string> SkuAsync(Guid producto) => ScalarAsync<string>($"SELECT sku FROM producto WHERE id = '{producto}'");

    private async Task<Guid> SucursalAsync(string abreviatura)
    {
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var letras = new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]);
        var empresa = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = "L" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), razonSocial = "EMPRESA LISTA", tipoPersona = "moral",
            rfc = letras + FechaHomoclaveRfc(), regimenFiscal = "601", regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        var sucursal = await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa.GetProperty("id").GetGuid()}/sucursales",
            new { abreviatura, nombre = abreviatura + " " + Guid.NewGuid().ToString("N")[..4] }), HttpStatusCode.Created);
        return sucursal.GetProperty("id").GetGuid();
    }
}
