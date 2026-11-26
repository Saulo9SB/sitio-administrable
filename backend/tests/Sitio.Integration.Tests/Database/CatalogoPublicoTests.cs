using System.Text.Json;
using static Sitio.Integration.Tests.Database.CategoriaTests;
using static Sitio.Integration.Tests.Database.DatosPrueba;
using static Sitio.Integration.Tests.Database.ProductoTests;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-034: vistas públicas del catálogo (v_public_producto, v_public_categoria, v_public_tienda).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class CatalogoPublicoTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private const string Martillo = "md5('producto:martillo')::uuid";

    private static string Existencia(string almacen, int stock, int reservado = 0) =>
        "INSERT INTO existencia (producto_id, almacen_id, stock, reservado, minimo, created_at, updated_at, updated_by) " +
        $"VALUES ({Martillo}, {almacen}, {stock}, {reservado}, 0, now(), now(), 'prueba');";

    private static string Imagen(int orden, bool principal) =>
        "INSERT INTO producto_imagen (id, producto_id, imagen_clave, texto_alternativo, orden, es_principal, ancho, alto, created_at, updated_at, updated_by) " +
        $"VALUES (md5('img:{orden}')::uuid, {Martillo}, 'productos/martillo-{orden}', 'Martillo vista {orden}', {orden}, {(principal ? "true" : "false")}, 800, 600, now(), now(), 'prueba');";

    /// <summary>
    /// Martillo publicado y en línea, con categoría "Herramienta manual", marca Truper, dos imágenes
    /// (la principal es la segunda) y existencias: CENTRO-A01 10 (3 apartadas), NORTE-A01 5 y la
    /// bodega CENTRO-A02 100, que no cuenta. Además una pinza publicada pero no en línea.
    /// </summary>
    private static readonly string Catalogo =
        Base +
        SqlProductoCompleto("Martillo", "martillo") +
        SqlCategoria("Herramienta manual", "herramienta-manual") +
        SqlCategoria("Temporada", "temporada", activa: false) +
        $"INSERT INTO producto_categoria (producto_id, categoria_id, es_principal) VALUES ({Martillo}, md5('categoria:herramienta-manual')::uuid, true);" +
        "INSERT INTO marca (id, nombre, slug, activa, orden, created_at, updated_at, updated_by) " +
        "VALUES (md5('marca:truper')::uuid, 'Truper', 'truper', true, 0, now(), now(), 'prueba');" +
        $"INSERT INTO producto_marca (producto_id, marca_id, orden) VALUES ({Martillo}, md5('marca:truper')::uuid, 1);" +
        Imagen(1, principal: false) + Imagen(2, principal: true) +
        "UPDATE producto SET estado = 'publicado', vender_en_linea = true, descripcion_corta = 'De uña, mango de fibra' WHERE slug = 'martillo';" +
        Existencia(A01(Centro), 10, 3) + Existencia(A01(Norte), 5) + Existencia(CentroA02, 100) +
        SqlProductoCompleto("Pinza", "pinza") +
        "INSERT INTO producto_categoria (producto_id, categoria_id, es_principal) VALUES (md5('producto:pinza')::uuid, md5('categoria:herramienta-manual')::uuid, true);" +
        "UPDATE producto SET estado = 'publicado' WHERE slug = 'pinza';" +
        "SET CONSTRAINTS ALL IMMEDIATE;";

    private static async Task<JsonElement> JsonAsync(Sql sql, string columna) =>
        JsonDocument.Parse(await sql.ScalarAsync<string>($"SELECT {columna}::text FROM v_public_producto WHERE slug = 'martillo'")).RootElement;

    [Fact]
    public Task Only_published_online_products_appear() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Catalogo);
        Assert.Equal("martillo", await sql.ScalarAsync<string>("SELECT string_agg(slug, ',') FROM v_public_producto"));
    });

    [Fact]
    public Task Available_is_the_sum_of_main_warehouses_of_active_branches() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Catalogo);
        Assert.Equal(12m, await sql.ScalarAsync<decimal>("SELECT disponible FROM v_public_producto WHERE slug = 'martillo'"));

        await sql.ExecAsync($"UPDATE sucursal SET activa = false WHERE id = {Norte};");
        Assert.Equal(7m, await sql.ScalarAsync<decimal>("SELECT disponible FROM v_public_producto WHERE slug = 'martillo'"));
    });

    [Fact]
    public Task Product_without_stock_appears_with_zero_available() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Catalogo + "DELETE FROM existencia WHERE producto_id = " + Martillo + ";");
        Assert.Equal(0m, await sql.ScalarAsync<decimal>("SELECT disponible FROM v_public_producto WHERE slug = 'martillo'"));
    });

    [Fact]
    public Task Images_come_main_first_and_with_unit_rules() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Catalogo);
        var imagenes = await JsonAsync(sql, "imagenes");
        Assert.Equal(["productos/martillo-2", "productos/martillo-1"], imagenes.EnumerateArray().Select(i => i.GetProperty("key").GetString()));
        Assert.Equal(800, imagenes[0].GetProperty("width").GetInt32());

        Assert.Equal("pza:0:1", await sql.ScalarAsync<string>(
            "SELECT lower(unidad_abreviatura) || ':' || unidad_decimales || ':' || trunc(unidad_cantidad_minima) FROM v_public_producto WHERE slug = 'martillo'"));
    });

    [Fact]
    public Task Only_active_categories_and_brands_are_listed() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Catalogo +
            "INSERT INTO producto_categoria (producto_id, categoria_id, es_principal) VALUES (" + Martillo + ", md5('categoria:temporada')::uuid, false);");
        Assert.Equal(["herramienta-manual"], (await JsonAsync(sql, "categorias")).EnumerateArray().Select(c => c.GetProperty("slug").GetString()));
        Assert.Equal(["Truper"], (await JsonAsync(sql, "marcas")).EnumerateArray().Select(m => m.GetProperty("nombre").GetString()));
    });

    [Theory]
    [InlineData("martillo")]
    [InlineData("truper")]
    [InlineData("herramienta")]
    [InlineData("una")]      // "uña" normalizado
    public Task Search_text_is_normalized(string termino) => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Catalogo);
        Assert.Equal(1L, await sql.ScalarAsync<long>($"SELECT count(*) FROM v_public_producto WHERE busqueda LIKE '%{termino}%'"));
    });

    [Fact]
    public Task Categories_view_counts_only_public_products() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Catalogo);
        Assert.Equal("herramienta-manual:1", await sql.ScalarAsync<string>(
            "SELECT string_agg(slug || ':' || productos, ',') FROM v_public_categoria"));
    });

    [Fact]
    public Task Public_role_reads_the_catalog_views() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Catalogo + "GRANT rol_public TO CURRENT_USER; SET LOCAL ROLE rol_public;");
        Assert.Equal(1L, await sql.ScalarAsync<long>("SELECT count(*) FROM v_public_producto"));
        Assert.Equal(1L, await sql.ScalarAsync<long>("SELECT count(*) FROM v_public_categoria"));
        Assert.Equal(1L, await sql.ScalarAsync<long>("SELECT count(*) FROM v_public_tienda"));
    });

    [Fact]
    public Task Public_role_cannot_read_products_directly() =>
        AssertRejectedAsync("42501", "GRANT rol_public TO CURRENT_USER; SET LOCAL ROLE rol_public; SELECT 1 FROM producto;");

    [Fact]
    public Task Product_view_does_not_expose_tax_data() => InRollbackAsync(async sql =>
        Assert.Equal(0L, await sql.ScalarAsync<long>(
            "SELECT count(*) FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = 'v_public_producto' " +
            "AND column_name IN ('clave_prod_serv', 'objeto_impuesto', 'tasa_iva', 'estado', 'updated_by')")));

    [Fact]
    public Task Availability_view_is_per_branch_main_warehouse() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Catalogo + "GRANT rol_public TO CURRENT_USER; SET LOCAL ROLE rol_public;");
        Assert.Equal(7m, await sql.ScalarAsync<decimal>($"SELECT disponible FROM v_public_disponibilidad WHERE sucursal_id = {Centro}"));
        Assert.Equal(5m, await sql.ScalarAsync<decimal>($"SELECT disponible FROM v_public_disponibilidad WHERE sucursal_id = {Norte}"));
        Assert.Equal(2L, await sql.ScalarAsync<long>("SELECT count(*) FROM v_public_disponibilidad"));
    });

    private const string Buscar = "SELECT string_agg(slug, ',') FROM fn_public_productos";

    [Fact]
    public Task Search_ignores_accents_and_case() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Catalogo + "GRANT rol_public TO CURRENT_USER; SET LOCAL ROLE rol_public;");
        Assert.Equal("martillo", await sql.ScalarAsync<string>($"{Buscar}('UÑA', NULL, NULL, NULL, 'relevancia', 24, 0)"));
        Assert.Equal("martillo", await sql.ScalarAsync<string>($"{Buscar}('truper', 'herramienta-manual', 'truper', NULL, 'nombre', 24, 0)"));
        Assert.Equal(0L, await sql.ScalarAsync<long>("SELECT count(*) FROM fn_public_productos('%', NULL, NULL, NULL, 'nombre', 24, 0)"));
        Assert.Equal(0L, await sql.ScalarAsync<long>("SELECT count(*) FROM fn_public_productos(NULL, 'temporada', NULL, NULL, 'nombre', 24, 0)"));
    });

    [Fact]
    public Task Search_orders_paginates_and_uses_branch_availability() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Catalogo +
            SqlProductoCompleto("Mazo", "mazo") +
            "INSERT INTO producto_categoria (producto_id, categoria_id, es_principal) VALUES (md5('producto:mazo')::uuid, md5('categoria:herramienta-manual')::uuid, true);" +
            "UPDATE producto SET estado = 'publicado', vender_en_linea = true, precio = 1 WHERE slug = 'mazo';" +
            "UPDATE producto SET precio = 500 WHERE slug = 'martillo';");
        Assert.Equal("mazo,martillo", await sql.ScalarAsync<string>($"{Buscar}(NULL, NULL, NULL, NULL, 'precio_asc', 24, 0)"));
        Assert.Equal("martillo,mazo", await sql.ScalarAsync<string>($"{Buscar}(NULL, NULL, NULL, NULL, 'precio_desc', 24, 0)"));
        Assert.Equal("mazo", await sql.ScalarAsync<string>($"{Buscar}(NULL, NULL, NULL, NULL, 'precio_asc', 1, 0)"));
        Assert.Equal(2L, await sql.ScalarAsync<long>("SELECT total FROM fn_public_productos(NULL, NULL, NULL, NULL, 'nombre', 1, 1)"));
        Assert.Equal(5m, await sql.ScalarAsync<decimal>($"SELECT disponible FROM fn_public_productos('martillo', NULL, NULL, {Norte}, 'relevancia', 24, 0)"));
        Assert.Equal(12m, await sql.ScalarAsync<decimal>("SELECT disponible FROM fn_public_productos('martillo', NULL, NULL, NULL, 'relevancia', 24, 0)"));
    });

    [Fact]
    public Task Search_answers_under_300_ms_with_a_thousand_products() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Base + SqlCategoria("Herramienta manual", "herramienta-manual") +
            "INSERT INTO producto (id, nombre, slug, estado, vender_en_linea, precio, unidad_medida_id, clave_prod_serv, objeto_impuesto, tasa_iva, created_at, updated_at, updated_by) " +
            "SELECT md5('p' || g)::uuid, 'Producto ' || g, 'producto-' || g, 'borrador', false, g, (SELECT id FROM unidad_medida WHERE clave = 'PZA'), '27111600', '02', 0.16, now(), now(), 'prueba' " +
            "FROM generate_series(1, 1000) g;" +
            "INSERT INTO producto_categoria (producto_id, categoria_id, es_principal) SELECT md5('p' || g)::uuid, md5('categoria:herramienta-manual')::uuid, true FROM generate_series(1, 1000) g;" +
            "UPDATE producto SET estado = 'publicado', vender_en_linea = true WHERE slug LIKE 'producto-%';" +
            "ANALYZE producto;");
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        await sql.ScalarAsync<long>("SELECT count(*) FROM fn_public_productos('producto 9', NULL, NULL, NULL, 'relevancia', 24, 0)");
        Assert.True(reloj.ElapsedMilliseconds < 300, $"Tardó {reloj.ElapsedMilliseconds} ms");
    });
}
