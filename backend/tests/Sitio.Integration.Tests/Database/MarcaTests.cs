using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Domain.Productos;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-049: catálogo de marcas con nombre único normalizado entre activas y slug único.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class MarcaTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private static string Marca(string nombre, string slug, bool activa = true) =>
        "INSERT INTO marca (id, nombre, slug, activa, orden, created_at, updated_at, updated_by) " +
        $"VALUES (md5(random()::text || clock_timestamp()::text)::uuid, '{nombre}', '{slug}', {(activa ? "true" : "false")}, 0, now(), now(), 'prueba');";

    [Theory]
    [InlineData("Truper", "truper")]
    [InlineData("Pétalos  del Sur", "petalos del sur")]   // acento y espacio doble
    [InlineData("  ÁRBOL ÑANDÚ ", "arbol nandu")]
    [InlineData("Dulces Doña Pía", "dulces dona pia")]
    public Task Normalized_name_ignores_case_accents_and_spaces(string nombre, string esperado) => InRollbackAsync(async sql =>
        Assert.Equal(esperado, await sql.ScalarAsync<string>($"SELECT normalizar_nombre('{nombre}')")));

    [Fact]
    public Task Normalizing_null_returns_null() => InRollbackAsync(async sql =>
        Assert.Equal(DBNull.Value, await sql.ScalarAsync<object>("SELECT normalizar_nombre(NULL)")));

    [Fact]
    public Task Truper_and_truper_active_are_rejected() =>
        AssertRejectedByAsync("ux_marca_nombre_activa", Marca("Truper", "truper") + Marca("truper", "truper-2"));

    [Fact]
    public Task Names_differing_only_by_accent_are_rejected() =>
        AssertRejectedByAsync("ux_marca_nombre_activa", Marca("Pétalos", "petalos") + Marca("Petalos", "petalos-2"));

    [Fact]
    public Task Inactive_brand_releases_its_name() =>
        AssertAcceptedAsync(Marca("Truper", "truper-vieja", activa: false) + Marca("TRUPER", "truper"));

    [Fact]
    public Task Reactivating_a_duplicate_is_rejected() => AssertRejectedByAsync(
        "ux_marca_nombre_activa",
        Marca("Truper", "truper-vieja", activa: false) + Marca("Truper", "truper") +
        "UPDATE marca SET activa = true WHERE slug = 'truper-vieja';");

    [Fact]
    public Task Repeated_slug_is_rejected_even_if_inactive() =>
        AssertRejectedByAsync("ix_marca_slug", Marca("Rosas A", "rosas", activa: false) + Marca("Rosas B", "rosas"));

    [Theory]
    [InlineData("Truper")]       // mayúsculas
    [InlineData("rosas-")]       // guion al final
    [InlineData("doña-pia")]     // ñ
    [InlineData("rosas del")]    // espacio
    public Task Invalid_slug_is_rejected(string slug) =>
        AssertRejectedByAsync("ck_marca_slug", Marca("Marca", slug));

    [Fact]
    public Task Blank_name_is_rejected() => AssertRejectedByAsync("ck_marca_nombre", Marca(" ", "vacia"));

    [Fact]
    public Task Logo_without_alt_is_rejected() => AssertRejectedByAsync(
        "ck_marca_logo_con_alt", Marca("Truper", "truper") + "UPDATE marca SET logo_clave = 'marcas/truper.webp';");

    [Fact]
    public async Task Ef_core_saves_inactive_brand_and_fills_audit()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var marca = new Marca("De la Rosa", "de-la-rosa", 3);
        context.Entry(marca).Property(m => m.Activa).CurrentValue = false;
        context.Marcas.Add(marca);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var leida = await context.Marcas.SingleAsync(m => m.Id == marca.Id);

        Assert.False(leida.Activa);
        Assert.Equal("de-la-rosa", leida.Slug);
        Assert.Equal("system", leida.UpdatedBy);
        await transaction.RollbackAsync();
    }
}
