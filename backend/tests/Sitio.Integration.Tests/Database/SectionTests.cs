using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sitio.Domain.Content;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-005: secciones e imágenes con diseño, orden único diferible y borrado en cascada.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class SectionTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private const string Audit = "now(), now(), 'prueba'";

    private static string InsertSection(string id, int order, string extra = "", string extraValues = "") =>
        $"INSERT INTO section (id, sort_order, created_at, updated_at, updated_by{extra}) VALUES ('{id}', {order}, {Audit}{extraValues});";

    private static string InsertImage(string id, string sectionId, int order, string alt = "Ramo de rosas rojas") =>
        $"INSERT INTO section_image (id, section_id, image_key, alt_text, sort_order, width, height, created_at, updated_at, updated_by) " +
        $"VALUES ('{id}', '{sectionId}', 'secciones/{id}.webp', '{alt}', {order}, 1600, 900, {Audit});";

    private const string S1 = "00000000-0000-7000-8000-000000000001";
    private const string S2 = "00000000-0000-7000-8000-000000000002";
    private const string I1 = "00000000-0000-7000-8000-0000000000a1";
    private const string I2 = "00000000-0000-7000-8000-0000000000a2";

    [Fact]
    public Task New_section_defaults_to_grid_and_hidden() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(InsertSection(S1, 1));

        Assert.Equal("grid", await sql.ScalarAsync<string>($"SELECT layout FROM section WHERE id = '{S1}'"));
        Assert.False(await sql.ScalarAsync<bool>($"SELECT is_visible FROM section WHERE id = '{S1}'"));
    });

    [Theory]
    [InlineData("carousel")]
    [InlineData("alternating")]
    public Task Valid_layouts_are_accepted(string layout) =>
        AssertAcceptedAsync(InsertSection(S1, 1, ", layout", $", '{layout}'"));

    [Fact]
    public Task Slider_layout_is_rejected() =>
        AssertRejectedByAsync("ck_section_layout", InsertSection(S1, 1, ", layout", ", 'slider'"));

    [Fact]
    public Task Duplicate_sort_order_is_rejected_at_commit() =>
        AssertRejectedByAsync("uq_section_sort_order", InsertSection(S1, 1) + InsertSection(S2, 1));

    [Fact]
    public Task Swapping_two_orders_in_one_transaction_is_allowed() => AssertAcceptedAsync(
        InsertSection(S1, 1) + InsertSection(S2, 2) +
        // Fila por fila: a mitad del camino las dos valen 2; la restricción diferida lo permite.
        $"UPDATE section SET sort_order = 2 WHERE id = '{S1}';" +
        $"UPDATE section SET sort_order = 1 WHERE id = '{S2}';");

    [Theory]
    [InlineData("ck_section_sort_order", 0)]
    [InlineData("ck_section_sort_order", -1)]
    public Task Non_positive_order_is_rejected(string constraint, int order) =>
        AssertRejectedByAsync(constraint, InsertSection(S1, order));

    [Theory]
    [InlineData("ck_section_title", ", title", ", '   '")]               // vacío: se guarda NULL
    [InlineData("ck_section_description", ", description", ", ''")]
    public Task Blank_optional_texts_are_rejected(string constraint, string column, string value) =>
        AssertRejectedByAsync(constraint, InsertSection(S1, 1, column, value));

    [Fact]
    public Task Texts_at_maximum_length_are_accepted() => AssertAcceptedAsync(
        InsertSection(S1, 1, ", title, description", ", repeat('t', 120), repeat('d', 2000)"));

    [Fact]
    public Task Description_over_2000_is_rejected() => AssertRejectedAsync(
        PostgresErrorCodes.StringDataRightTruncation, InsertSection(S1, 1, ", description", ", repeat('d', 2001)"));

    [Theory]
    [InlineData("abcd")]   // 4 < 5
    [InlineData(" Ramo")]  // sin recortar
    public Task Image_alt_text_out_of_range_is_rejected(string alt) =>
        AssertRejectedByAsync("ck_section_image_alt_text", InsertSection(S1, 1) + InsertImage(I1, S1, 1, alt));

    [Fact]
    public Task Image_with_zero_width_is_rejected() => AssertRejectedByAsync(
        "ck_section_image_dimensiones",
        InsertSection(S1, 1) + InsertImage(I1, S1, 1) + $"UPDATE section_image SET width = 0 WHERE id = '{I1}';");

    [Fact]
    public Task Image_order_is_unique_per_section_but_repeats_across_sections() => AssertAcceptedAsync(
        InsertSection(S1, 1) + InsertSection(S2, 2) + InsertImage(I1, S1, 1) + InsertImage(I2, S2, 1));

    [Fact]
    public Task Duplicate_image_order_in_same_section_is_rejected() => AssertRejectedByAsync(
        "uq_section_image_section_id_sort_order",
        InsertSection(S1, 1) + InsertImage(I1, S1, 1) + InsertImage(I2, S1, 1));

    [Fact]
    public Task Image_for_missing_section_is_rejected() =>
        AssertRejectedByAsync("fk_section_image_section_section_id", InsertImage(I1, S1, 1));

    /// <summary>API-024: el trigger del máximo (30 por sección) protege aunque la API no lo revise.</summary>
    private static string Insert30Images(string sectionId) =>
        "INSERT INTO section_image (id, section_id, image_key, alt_text, sort_order, width, height, created_at, updated_at, updated_by) " +
        $"SELECT md5('{sectionId}' || g)::uuid, '{sectionId}', 'secciones/x' || g, 'Ramo de rosas', g, 1600, 900, {Audit} FROM generate_series(1, 30) g;";

    [Fact]
    public Task Thirty_images_per_section_are_accepted() => AssertAcceptedAsync(InsertSection(S1, 1) + Insert30Images(S1));

    [Fact]
    public Task Image_31_in_a_section_is_rejected() => AssertRejectedByAsync(
        "ck_section_image_maximo", InsertSection(S1, 1) + Insert30Images(S1) + InsertImage(I1, S1, 31));

    [Fact]
    public Task Moving_an_image_to_a_full_section_is_rejected() => AssertRejectedByAsync(
        "ck_section_image_maximo",
        InsertSection(S1, 1) + InsertSection(S2, 2) + Insert30Images(S1) + InsertImage(I2, S2, 1) +
        $"UPDATE section_image SET section_id = '{S1}', sort_order = 31 WHERE id = '{I2}';");

    [Fact]
    public Task Deleting_a_section_deletes_its_images() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(InsertSection(S1, 1) + InsertImage(I1, S1, 1) + InsertImage(I2, S1, 2));

        await sql.ExecAsync($"DELETE FROM section WHERE id = '{S1}'");

        Assert.Equal(0L, await sql.ScalarAsync<long>($"SELECT count(*) FROM section_image WHERE section_id = '{S1}'"));
    });

    [Fact]
    public async Task Ef_core_round_trip_maps_layout_images_and_audit()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var section = new Section(sortOrder: 1, SectionLayout.Alternating);
        context.Sections.Add(section);
        context.SectionImages.Add(new SectionImage(section.Id, "secciones/a.webp", "Fachada de la tienda", 1, 1600, 900));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var leida = await context.Sections.Include(s => s.Images).SingleAsync(s => s.Id == section.Id);

        Assert.Equal(SectionLayout.Alternating, leida.Layout);
        Assert.False(leida.IsVisible);
        Assert.Equal("Fachada de la tienda", Assert.Single(leida.Images).AltText);
        Assert.Equal(7, leida.Id.Version);
        Assert.NotEqual(default, leida.CreatedAt);
        await transaction.RollbackAsync();
    }
}
