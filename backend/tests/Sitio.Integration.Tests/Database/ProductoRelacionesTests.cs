using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Domain.Productos;
using Sitio.Infrastructure.Persistence;
using static Sitio.Integration.Tests.Database.CategoriaTests;
using static Sitio.Integration.Tests.Database.ProductoTests;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-022, DB-050 y DB-051: imágenes, categorías y marcas del producto.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class ProductoRelacionesTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private const string Martillo = "md5('producto:martillo')::uuid";

    private static string Imagen(int orden, bool principal = false, string producto = Martillo) => string.Create(
        CultureInfo.InvariantCulture,
        $"INSERT INTO producto_imagen (id, producto_id, imagen_clave, texto_alternativo, orden, es_principal, ancho, alto, created_at, updated_at, updated_by) " +
        $"VALUES (md5(random()::text || clock_timestamp()::text)::uuid, {producto}, 'productos/martillo-{orden}.webp', 'Martillo de uña vista {orden}', {orden}, {(principal ? "true" : "false")}, 800, 800, now(), now(), 'prueba');");

    private static string ConCategoria(string slug, bool principal) =>
        $"INSERT INTO producto_categoria (producto_id, categoria_id, es_principal) VALUES ({Martillo}, md5('categoria:' || '{slug}')::uuid, {(principal ? "true" : "false")});";

    private static string SqlMarca(string slug, bool activa = true) =>
        "INSERT INTO marca (id, nombre, slug, activa, orden, created_at, updated_at, updated_by) " +
        $"VALUES (md5('marca:' || '{slug}')::uuid, '{slug}', '{slug}', {(activa ? "true" : "false")}, 0, now(), now(), 'prueba');";

    private static string ConMarca(string slug, int orden) =>
        $"INSERT INTO producto_marca (producto_id, marca_id, orden) VALUES ({Martillo}, md5('marca:' || '{slug}')::uuid, {orden});";

    private static readonly string Base = SqlProducto("Martillo", "martillo");
    private static readonly string BaseCompleto = SqlProductoCompleto("Martillo", "martillo");
    private const string Publicar = "UPDATE producto SET estado = 'publicado' WHERE slug = 'martillo';";

    // ---- DB-022: imágenes ----

    [Fact]
    public Task Five_images_with_one_main_are_accepted() =>
        AssertAcceptedAsync(Base + Imagen(1, principal: true) + Imagen(2) + Imagen(3) + Imagen(4) + Imagen(5));

    [Fact]
    public Task Sixth_image_is_rejected() => AssertRejectedByAsync(
        "ck_producto_imagen_maximo",
        Base + Imagen(1, principal: true) + Imagen(2) + Imagen(3) + Imagen(4) + Imagen(5) + Imagen(6));

    [Fact]
    public Task Two_main_images_are_rejected() =>
        AssertRejectedByAsync("ux_producto_imagen_principal", Base + Imagen(1, principal: true) + Imagen(2, principal: true));

    [Fact]
    public Task Repeated_image_order_is_rejected() =>
        AssertRejectedByAsync("uq_producto_imagen_producto_id_orden", Base + Imagen(1, principal: true) + Imagen(1));

    [Fact]
    public Task Swapping_image_order_in_one_transaction_is_accepted() => AssertAcceptedAsync(
        Base + Imagen(1, principal: true) + Imagen(2) +
        "UPDATE producto_imagen SET orden = 3 - orden WHERE producto_id = " + Martillo + ";");

    [Fact]
    public Task Short_alt_text_is_rejected() => AssertRejectedByAsync(
        "ck_producto_imagen_texto_alternativo", Base + Imagen(1).Replace("'Martillo de uña vista 1'", "'foto'", StringComparison.Ordinal));

    [Fact]
    public Task Deleting_the_product_deletes_its_images() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Base + Imagen(1, principal: true) + Imagen(2));
        await sql.ExecAsync("DELETE FROM producto WHERE slug = 'martillo';");
        Assert.Equal(0L, await sql.ScalarAsync<long>("SELECT count(*) FROM producto_imagen"));
    });

    // ---- DB-050: categorías ----

    [Fact]
    public Task Product_with_several_categories_and_one_main_is_accepted() => AssertAcceptedAsync(
        Base + SqlCategoria("Regalos", "regalos") + SqlCategoria("Chocolates", "chocolates") +
        ConCategoria("regalos", principal: true) + ConCategoria("chocolates", principal: false));

    [Fact]
    public Task Two_main_categories_are_rejected() => AssertRejectedByAsync(
        "ux_producto_categoria_principal",
        Base + SqlCategoria("Regalos", "regalos") + SqlCategoria("Chocolates", "chocolates") +
        ConCategoria("regalos", principal: true) + ConCategoria("chocolates", principal: true));

    [Fact]
    public Task Same_category_twice_is_rejected() => AssertRejectedByAsync(
        "pk_producto_categoria",
        Base + SqlCategoria("Regalos", "regalos") + ConCategoria("regalos", principal: true) + ConCategoria("regalos", principal: false));

    [Fact]
    public Task Categories_without_a_main_one_are_rejected() => AssertRejectedByAsync(
        "ck_producto_categoria_principal",
        Base + SqlCategoria("Regalos", "regalos") + ConCategoria("regalos", principal: false));

    [Fact]
    public Task Changing_the_main_category_inside_a_transaction_is_accepted() => AssertAcceptedAsync(
        Base + SqlCategoria("Regalos", "regalos") + SqlCategoria("Chocolates", "chocolates") +
        ConCategoria("regalos", principal: true) + ConCategoria("chocolates", principal: false) +
        "UPDATE producto_categoria SET es_principal = NOT es_principal WHERE producto_id = " + Martillo + ";");

    [Fact]
    public Task Draft_without_categories_is_accepted() => AssertAcceptedAsync(Base);

    [Fact]
    public Task Published_without_category_is_rejected() =>
        AssertRejectedByAsync("ck_producto_publicado_categoria", BaseCompleto + Publicar);

    [Fact]
    public Task Published_with_active_main_category_is_accepted() => AssertAcceptedAsync(
        BaseCompleto + SqlCategoria("Herramienta manual", "herramienta-manual") + ConCategoria("herramienta-manual", principal: true) + Publicar);

    [Fact]
    public Task Published_whose_main_category_is_inactive_is_rejected() => AssertRejectedByAsync(
        "ck_producto_publicado_categoria",
        BaseCompleto + SqlCategoria("Temporada", "temporada", activa: false) + ConCategoria("temporada", principal: true) + Publicar);

    [Fact]
    public Task Deactivating_the_main_category_of_a_published_product_is_rejected() => AssertRejectedByAsync(
        "ck_producto_publicado_categoria",
        BaseCompleto + SqlCategoria("Regalos", "regalos") + ConCategoria("regalos", principal: true) + Publicar +
        "SET CONSTRAINTS ALL IMMEDIATE;" +
        "UPDATE categoria SET activa = false WHERE slug = 'regalos';");

    [Fact]
    public Task Removing_the_last_category_of_a_published_product_is_rejected() => AssertRejectedByAsync(
        "ck_producto_publicado_categoria",
        BaseCompleto + SqlCategoria("Regalos", "regalos") + ConCategoria("regalos", principal: true) + Publicar +
        "SET CONSTRAINTS ALL IMMEDIATE;" +
        "DELETE FROM producto_categoria WHERE producto_id = " + Martillo + ";");

    [Fact]
    public Task Category_in_use_cannot_be_deleted() => AssertRejectedByAsync(
        "fk_producto_categoria_categoria_categoria_id",
        Base + SqlCategoria("Regalos", "regalos") + ConCategoria("regalos", principal: true) +
        "DELETE FROM categoria WHERE slug = 'regalos';");

    // ---- DB-051: marcas ----

    [Fact]
    public Task Product_without_brand_can_be_published() => AssertAcceptedAsync(
        BaseCompleto + SqlCategoria("Regalos", "regalos") + ConCategoria("regalos", principal: true) + Publicar);

    [Fact]
    public Task Several_brands_in_order_are_accepted() =>
        AssertAcceptedAsync(Base + SqlMarca("truper") + SqlMarca("pretul") + ConMarca("truper", 1) + ConMarca("pretul", 2));

    [Fact]
    public Task Same_brand_twice_is_rejected() =>
        AssertRejectedByAsync("pk_producto_marca", Base + SqlMarca("truper") + ConMarca("truper", 1) + ConMarca("truper", 2));

    [Fact]
    public Task Inactive_brand_cannot_be_assigned() =>
        AssertRejectedByAsync("ck_producto_marca_activa", Base + SqlMarca("vieja", activa: false) + ConMarca("vieja", 1));

    [Fact]
    public Task Deactivating_an_assigned_brand_keeps_the_relation() => AssertAcceptedAsync(
        Base + SqlMarca("truper") + ConMarca("truper", 1) + "UPDATE marca SET activa = false WHERE slug = 'truper';");

    [Fact]
    public Task Repeated_brand_order_is_rejected() => AssertRejectedByAsync(
        "uq_producto_marca_producto_id_orden",
        Base + SqlMarca("truper") + SqlMarca("pretul") + ConMarca("truper", 1) + ConMarca("pretul", 1));

    [Fact]
    public async Task Ef_core_saves_relations_and_reads_the_card_brand()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var producto = new Producto("Ramo de rosas", "ramo-de-rosas");
        var categoria = new Categoria("Flores", "flores", 1);
        var marcaA = new Marca("Pétalos", "petalos", 1);
        var marcaB = new Marca("Rosal", "rosal", 2);
        context.AddRange(producto, categoria, marcaA, marcaB);
        await context.SaveChangesAsync();
        context.AddRange(
            new ProductoCategoria(producto.Id, categoria.Id, esPrincipal: true),
            new ProductoMarca(producto.Id, marcaB.Id, 2),
            new ProductoMarca(producto.Id, marcaA.Id, 1),
            new ProductoImagen(producto.Id, "productos/ramo.webp", "Ramo de doce rosas rojas", 1, esPrincipal: true, 1200, 1200));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var marcaTarjeta = await context.ProductoMarcas.Where(pm => pm.ProductoId == producto.Id)
            .OrderBy(pm => pm.Orden).Select(pm => pm.MarcaId).FirstAsync();

        Assert.Equal(marcaA.Id, marcaTarjeta);
        Assert.Equal(1, await context.ProductoCategorias.CountAsync(pc => pc.ProductoId == producto.Id && pc.EsPrincipal));
        Assert.Equal("system", (await context.ProductoImagenes.SingleAsync(i => i.ProductoId == producto.Id)).UpdatedBy);
        await transaction.RollbackAsync();
    }
}
