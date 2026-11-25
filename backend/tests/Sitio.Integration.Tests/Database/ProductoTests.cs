using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Domain.Productos;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-020 y DB-021: producto, SKU por secuencia, nombre normalizado, código de barras y regla de publicación.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class ProductoTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private const string Pieza = "(SELECT id FROM unidad_medida WHERE clave = 'PZA')";

    /// <summary>Alta de producto sin SKU: lo pone la secuencia.</summary>
    internal static string SqlProducto(string nombre, string slug, string estado = "borrador", string? extra = null, string? valores = null) =>
        $"INSERT INTO producto (id, nombre, slug, estado, vender_en_linea, created_at, updated_at, updated_by{extra}) " +
        $"VALUES (md5('producto:' || '{slug}')::uuid, '{nombre}', '{slug}', '{estado}', false, now(), now(), 'prueba'{valores});";

    /// <summary>Producto con todos los datos para publicarse (sin categoría: esa la exige DB-050).</summary>
    internal static string SqlProductoCompleto(string nombre, string slug, string estado = "borrador") => SqlProducto(
        nombre, slug, estado,
        ", precio, clave_prod_serv, unidad_medida_id, objeto_impuesto, tasa_iva",
        $", 189.00, '27111600', {Pieza}, '02', 0.16");

    [Fact]
    public async Task Ef_core_gets_the_sku_from_the_sequence()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var primero = new Producto("Martillo de uña", "martillo-de-una");
        var segundo = new Producto("Pinza de electricista", "pinza-de-electricista");
        context.Productos.AddRange(primero, segundo);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var leido = await context.Productos.SingleAsync(p => p.Id == primero.Id);

        Assert.Matches("^P-[0-9]{6}$", primero.Sku);
        Assert.Equal(primero.Sku, leido.Sku);
        Assert.NotEqual(primero.Sku, segundo.Sku);
        Assert.Equal(EstadoProducto.Borrador, leido.Estado);
        Assert.Equal("system", leido.UpdatedBy);
        await transaction.RollbackAsync();
    }

    [Fact]
    public Task Changing_sku_is_rejected() => AssertRejectedAsync(
        "23001", SqlProducto("Martillo", "martillo") + "UPDATE producto SET sku = 'P-999999' WHERE slug = 'martillo';");

    [Fact]
    public Task Sku_with_wrong_format_is_rejected() => AssertRejectedByAsync(
        "ck_producto_sku", SqlProducto("Martillo", "martillo", extra: ", sku", valores: ", 'X-1'"));

    [Fact]
    public Task Duplicate_normalized_active_name_is_rejected() => AssertRejectedByAsync(
        "ux_producto_nombre_activo", SqlProducto("Martillo", "martillo-a") + SqlProducto("MARTÍLLO", "martillo-b"));

    [Fact]
    public Task Inactive_product_releases_its_name() => AssertAcceptedAsync(
        SqlProducto("Martillo", "martillo-viejo", "inactivo") + SqlProducto("martillo", "martillo-nuevo"));

    [Fact]
    public Task Duplicate_barcode_is_rejected() => AssertRejectedByAsync(
        "ix_producto_codigo_barras",
        SqlProducto("Pinza A", "pinza-a", extra: ", codigo_barras", valores: ", '7501234567890'") +
        SqlProducto("Pinza B", "pinza-b", extra: ", codigo_barras", valores: ", '7501234567890'"));

    [Theory]
    [InlineData("1234567")]          // 7 dígitos
    [InlineData("75012345A7890")]    // letra
    public Task Invalid_barcode_is_rejected(string codigo) => AssertRejectedByAsync(
        "ck_producto_barcode", SqlProducto("Pinza", "pinza", extra: ", codigo_barras", valores: $", '{codigo}'"));

    [Fact]
    public Task Barcode_longer_than_14_digits_is_rejected() => AssertRejectedAsync(
        "22001", SqlProducto("Pinza", "pinza", extra: ", codigo_barras", valores: ", '123456789012345'"));

    [Fact]
    public Task Several_products_without_barcode_are_accepted() =>
        AssertAcceptedAsync(SqlProducto("Pinza A", "pinza-a") + SqlProducto("Pinza B", "pinza-b"));

    [Fact]
    public Task Reserved_sat_key_is_rejected() => AssertRejectedByAsync(
        "ck_producto_clave_reservada", SqlProducto("Pinza", "pinza", extra: ", clave_prod_serv", valores: ", '01010101'"));

    [Fact]
    public Task Not_taxable_with_vat_rate_is_rejected() => AssertRejectedByAsync(
        "ck_producto_iva_objeto",
        SqlProducto("Pinza", "pinza", extra: ", objeto_impuesto, tasa_iva", valores: ", '01', 0.16"));

    [Fact]
    public Task Blank_description_is_rejected() => AssertRejectedByAsync(
        "ck_producto_descripcion", SqlProducto("Pinza", "pinza", extra: ", descripcion", valores: ", '   '"));

    [Fact]
    public Task Draft_only_needs_the_name() => AssertAcceptedAsync(SqlProducto("Martillo", "martillo"));

    [Theory]
    [InlineData("precio")]
    [InlineData("clave_prod_serv")]
    [InlineData("unidad_medida_id")]
    [InlineData("objeto_impuesto")]
    public Task Removing_a_required_field_from_a_published_product_is_rejected(string campo) => AssertRejectedByAsync(
        "ck_producto_publicable",
        SqlProductoCompleto("Martillo", "martillo") +
        $"UPDATE producto SET {campo} = NULL WHERE slug = 'martillo';" +
        "UPDATE producto SET estado = 'publicado' WHERE slug = 'martillo';");

    [Fact]
    public Task Publishing_an_incomplete_product_is_rejected() => AssertRejectedByAsync(
        "ck_producto_publicable", SqlProducto("Martillo", "martillo", "publicado"));

    [Fact]
    public Task Exempt_product_without_vat_rate_can_be_complete() => AssertAcceptedAsync(
        SqlProductoCompleto("Martillo", "martillo") + "UPDATE producto SET tasa_iva = NULL WHERE slug = 'martillo';");
}
