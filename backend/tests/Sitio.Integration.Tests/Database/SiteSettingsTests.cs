using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sitio.Domain.Common;
using Sitio.Infrastructure.Persistence;
using Sitio.Infrastructure.Persistence.Seeds;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-004: configuración del Home con registro único, longitudes y hero con su alt.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class SiteSettingsTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    [Fact]
    public async Task Migration_creates_exactly_one_row_with_seed_text()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();

        var filas = await context.SiteSettings.AsNoTracking().ToListAsync();

        var home = Assert.Single(filas);
        Assert.Equal(1, home.Id);
        Assert.Equal(ContentSeed.HomeTitle, home.Title);
        Assert.Null(home.HeroImageKey);
        Assert.Equal(AuditableEntity.SystemUser, home.UpdatedBy);
    }

    [Fact]
    public Task Second_row_is_rejected_by_singleton_check() => AssertRejectedByAsync(
        "ck_site_settings_singleton",
        "INSERT INTO site_settings (id, title, objective, created_at, updated_at, updated_by) VALUES (2, 'Otro', 'Otro objetivo largo', now(), now(), 'x')");

    [Fact]
    public async Task Duplicate_id_one_is_rejected_by_primary_key()
    {
        var error = await ViolationAsync(
            "INSERT INTO site_settings (id, title, objective, created_at, updated_at, updated_by) VALUES (1, 'Otro', 'Otro objetivo largo', now(), now(), 'x')");

        Assert.Equal("pk_site_settings", error.ConstraintName);
    }

    [Theory]
    [InlineData("ck_site_settings_title", "title = 'ab'")]                       // 2 < 3
    [InlineData("ck_site_settings_title", "title = '  Mi negocio'")]             // sin recortar
    [InlineData("ck_site_settings_objective", "objective = 'corto'")]            // 5 < 10
    [InlineData("ck_site_settings_hero_con_alt", "hero_image_key = 'home/hero.webp'")]          // hero sin alt
    [InlineData("ck_site_settings_hero_con_alt", "hero_image_alt = 'Fachada de la tienda'")]    // alt sin hero
    [InlineData("ck_site_settings_hero_image_alt", "hero_image_key = 'h.webp', hero_image_alt = 'abcd'")] // alt de 4
    public Task Invalid_values_are_rejected(string constraint, string set) =>
        AssertRejectedByAsync(constraint, $"UPDATE site_settings SET {set} WHERE id = 1");

    [Theory]
    [InlineData("title = repeat('a', 121)")]          // 121 > 120
    [InlineData("objective = repeat('a', 1001)")]     // 1001 > 1000
    [InlineData("hero_image_key = repeat('a', 301), hero_image_alt = 'abcde'")]
    public Task Values_over_the_maximum_are_rejected_by_column_length(string set) =>
        AssertRejectedAsync(PostgresErrorCodes.StringDataRightTruncation, $"UPDATE site_settings SET {set} WHERE id = 1");

    [Theory]
    [InlineData("title = 'abc', objective = repeat('a', 10)")]                  // mínimos exactos
    [InlineData("title = repeat('a', 120), objective = repeat('a', 1000)")]      // máximos exactos
    [InlineData("hero_image_key = 'home/hero.webp', hero_image_alt = 'abcde'")]  // alt de 5
    public Task Boundary_values_are_accepted(string set) =>
        AssertAcceptedAsync($"UPDATE site_settings SET {set} WHERE id = 1");

    [Fact]
    public async Task Deleting_the_row_is_rejected()
    {
        var error = await ViolationAsync("DELETE FROM site_settings");

        Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
    }

    [Fact]
    public Task Running_the_seed_again_does_not_duplicate_or_overwrite() =>
        InRollbackAsync(async sql =>
        {
            await sql.ExecAsync("UPDATE site_settings SET title = 'Florería Luna' WHERE id = 1");
            await sql.ExecAsync(ContentSeed.SiteSettingsSql);

            Assert.Equal(1L, await sql.ScalarAsync<long>("SELECT count(*) FROM site_settings"));
            Assert.Equal("Florería Luna", await sql.ScalarAsync<string>("SELECT title FROM site_settings"));
        });
}
