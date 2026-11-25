using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sitio.Infrastructure.Persistence;
using Sitio.Infrastructure.Persistence.Seeds;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-047: catálogo de paletas, semilla y configuración del tema de registro único.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public partial class TemaTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private static string Paleta(string clave, string marca = "#123456", string acento = "#abcdef", string nombre = "Propia") =>
        "INSERT INTO paleta_tema (id, clave, nombre, color_marca, color_acento, es_predefinida, orden, created_at, updated_at, updated_by) " +
        $"VALUES (md5('{clave}')::uuid, '{clave}', '{nombre}', '{marca}', '{acento}', FALSE, 10, now(), now(), 'prueba');";

    [Fact]
    public async Task Seed_loads_the_four_predefined_palettes_and_points_configuration_to_base()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();

        var paletas = await context.PaletasTema.AsNoTracking().OrderBy(p => p.Orden).ToListAsync();
        var config = Assert.Single(await context.TemaConfiguracion.AsNoTracking().ToListAsync());

        Assert.Equal(["base", "ferreteria", "floreria", "dulceria"], paletas.Select(p => p.Clave));
        Assert.All(paletas, p => Assert.True(p.EsPredefinida));
        Assert.Equal(paletas[0].Id, config.PaletaId);
        Assert.Null(config.ColorMarca);
        Assert.Null(config.ColorAcento);
    }

    [Fact]
    public void Seed_matches_the_palettes_of_the_tema_package()
    {
        // Las dos listas deben ser iguales: la BD guarda los colores, @sitio/tema calcula con ellos.
        var ts = File.ReadAllText(Path.Combine(RepoRoot(), "packages", "tema", "src", "paletas.ts"));
        var enPaquete = PaletaTs().Matches(ts)
            .Select(m => (m.Groups["clave"].Value, m.Groups["nombre"].Value, m.Groups["marca"].Value, m.Groups["acento"].Value))
            .ToList();

        Assert.Equal(TemaSeed.Paletas, enPaquete);
    }

    [Fact]
    public Task Running_the_seed_again_keeps_the_chosen_palette_and_custom_colors() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(
            "UPDATE tema_configuracion SET paleta_id = (SELECT id FROM paleta_tema WHERE clave = 'floreria'), color_acento = '#ff0066'");

        await sql.ExecAsync(TemaSeed.UpsertSql());

        Assert.Equal(4L, await sql.ScalarAsync<long>("SELECT count(*) FROM paleta_tema"));
        Assert.Equal("floreria", await sql.ScalarAsync<string>(
            "SELECT p.clave FROM tema_configuracion c JOIN paleta_tema p ON p.id = c.paleta_id"));
        Assert.Equal("#ff0066", await sql.ScalarAsync<string>("SELECT color_acento FROM tema_configuracion"));
    });

    [Fact]
    public Task Predefined_palette_ids_are_the_same_in_every_environment() => InRollbackAsync(async sql =>
        Assert.Equal(
            await sql.ScalarAsync<Guid>("SELECT md5('paleta_tema:base')::uuid"),
            await sql.ScalarAsync<Guid>("SELECT id FROM paleta_tema WHERE clave = 'base'")));

    [Theory]
    [InlineData("#1D4F80")]   // mayúsculas: el admin normaliza antes de guardar
    [InlineData("#1d4f8")]    // 5 dígitos
    [InlineData("1d4f800")]   // sin #
    [InlineData("#1d4g80")]   // no es hexadecimal
    public Task Invalid_hex_is_rejected(string hex) =>
        AssertRejectedByAsync("ck_paleta_tema_color_marca", Paleta("propia", marca: hex));

    [Fact]
    public Task Invalid_custom_color_in_configuration_is_rejected() => AssertRejectedByAsync(
        "ck_tema_configuracion_color_acento", "UPDATE tema_configuracion SET color_acento = 'rojo'");

    [Fact]
    public Task Custom_palette_is_accepted() => AssertAcceptedAsync(Paleta("mi-paleta", "#000000", "#ffffff"));

    [Theory]
    [InlineData("Mi Paleta")]
    [InlineData("mi_paleta")]
    [InlineData("-mi")]
    public Task Invalid_palette_key_is_rejected(string clave) =>
        AssertRejectedByAsync("ck_paleta_tema_clave", Paleta(clave));

    [Fact]
    public Task Duplicate_palette_key_is_rejected() =>
        AssertRejectedByAsync("ix_paleta_tema_clave", Paleta("floreria"));

    [Fact]
    public async Task Deleting_a_predefined_palette_is_rejected()
    {
        var error = await ViolationAsync("DELETE FROM paleta_tema WHERE clave = 'dulceria'");

        Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
        Assert.Contains("Dulcería", error.MessageText, StringComparison.Ordinal);
    }

    [Fact]
    public Task Deleting_an_unused_custom_palette_is_allowed() => AssertAcceptedAsync(
        Paleta("temporal") + "DELETE FROM paleta_tema WHERE clave = 'temporal';");

    [Fact]
    public Task Deleting_the_palette_in_use_is_rejected_by_foreign_key() => AssertRejectedByAsync(
        "fk_tema_configuracion_paleta_tema_paleta_id",
        Paleta("en-uso") +
        "UPDATE tema_configuracion SET paleta_id = md5('en-uso')::uuid;" +
        "DELETE FROM paleta_tema WHERE clave = 'en-uso';");

    [Fact]
    public Task Second_configuration_row_is_rejected() => AssertRejectedByAsync(
        "ck_tema_configuracion_singleton",
        "INSERT INTO tema_configuracion (id, paleta_id, created_at, updated_at, updated_by) " +
        "SELECT 2, id, now(), now(), 'x' FROM paleta_tema WHERE clave = 'base'");

    [Fact]
    public Task Deleting_the_configuration_is_rejected() =>
        AssertRejectedAsync(PostgresErrorCodes.RestrictViolation, "DELETE FROM tema_configuracion");

    [Fact]
    public Task Logo_without_alt_is_rejected() => AssertRejectedByAsync(
        "ck_tema_configuracion_logo_con_alt", "UPDATE tema_configuracion SET logo_clave = 'tema/logo.svg'");

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "packages", "tema")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("No se encontró packages/tema subiendo desde la carpeta de las pruebas.");
    }

    [GeneratedRegex(@"\{\s*clave:\s*'(?<clave>[^']+)',\s*nombre:\s*'(?<nombre>[^']+)',\s*marca:\s*'(?<marca>#[0-9a-f]{6})',\s*acento:\s*'(?<acento>#[0-9a-f]{6})'\s*\}")]
    private static partial Regex PaletaTs();
}
