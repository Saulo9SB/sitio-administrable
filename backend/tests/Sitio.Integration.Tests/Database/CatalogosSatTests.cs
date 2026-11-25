using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Infrastructure;
using Sitio.Infrastructure.Persistence;
using Sitio.Infrastructure.Persistence.Seeds;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-008: catálogos SAT de régimen fiscal, uso CFDI y su compatibilidad.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class CatalogosSatTests(PostgreSqlFixture db) : IAsyncLifetime
{
    private ServiceProvider provider = null!;
    private SitioDbContext context = null!;

    public async Task InitializeAsync()
    {
        provider = new ServiceCollection().AddInfrastructure(db.ConnectionString).BuildServiceProvider();
        context = provider.CreateScope().ServiceProvider.GetRequiredService<SitioDbContext>();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await context.DisposeAsync();
        await provider.DisposeAsync();
    }

    [Fact]
    public async Task Catalogs_are_loaded()
    {
        Assert.Equal(CatalogosSatSeed.Regimenes.Count, await context.RegimenesFiscales.CountAsync());
        Assert.Equal(CatalogosSatSeed.Usos.Count, await context.UsosCfdi.CountAsync());
        Assert.Equal(19, CatalogosSatSeed.Regimenes.Count);
        Assert.Equal(24, CatalogosSatSeed.Usos.Count);
    }

    [Fact]
    public async Task Regimen_612_returns_only_compatible_uses()
    {
        var usos = await UsosPorRegimenAsync("612");

        string[] esperados =
        [
            "CP01", "D01", "D02", "D03", "D04", "D05", "D06", "D07", "D08", "D09", "D10",
            "G01", "G02", "G03", "I01", "I02", "I03", "I04", "I05", "I06", "I07", "I08", "S01",
        ];
        Assert.Equal(esperados.Order(StringComparer.Ordinal), usos);
        Assert.DoesNotContain("CN01", usos);
    }

    [Theory]
    [InlineData("605", "CN01", "G03")] // asalariado: nómina sí, gastos en general no
    [InlineData("616", "S01", "G01")]  // sin obligaciones fiscales: solo sin efectos y pagos
    [InlineData("601", "G03", "D01")]  // persona moral: no tiene deducciones personales
    public async Task Compatibility_includes_and_excludes_expected_uses(string regimen, string permitido, string prohibido)
    {
        var usos = await UsosPorRegimenAsync(regimen);

        Assert.Contains(permitido, usos);
        Assert.DoesNotContain(prohibido, usos);
    }

    [Fact]
    public async Task Regimen_616_only_allows_sin_efectos_and_pagos() =>
        Assert.Equal(["CP01", "S01"], await UsosPorRegimenAsync("616"));

    [Fact]
    public async Task Running_the_seed_again_does_not_duplicate_rows()
    {
        var antes = (await context.RegimenesFiscales.CountAsync(), await context.UsosCfdi.CountAsync(),
            await context.RegimenesFiscalesUsosCfdi.CountAsync());

        await context.Database.ExecuteSqlRawAsync(CatalogosSatSeed.UpsertSql());
        await context.Database.ExecuteSqlRawAsync(CatalogosSatSeed.UpsertSql());

        var despues = (await context.RegimenesFiscales.CountAsync(), await context.UsosCfdi.CountAsync(),
            await context.RegimenesFiscalesUsosCfdi.CountAsync());
        Assert.Equal(antes, despues);
    }

    [Fact]
    public async Task Seed_removes_compatibilities_that_are_no_longer_valid()
    {
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO sat_regimen_fiscal_uso_cfdi (regimen_fiscal_clave, uso_cfdi_clave) VALUES ('616', 'G03') ON CONFLICT DO NOTHING");

        await context.Database.ExecuteSqlRawAsync(CatalogosSatSeed.UpsertSql());

        Assert.DoesNotContain("G03", await UsosPorRegimenAsync("616"));
    }

    private async Task<List<string>> UsosPorRegimenAsync(string regimen) =>
        (await context.RegimenesFiscalesUsosCfdi
            .Where(x => x.RegimenFiscalClave == regimen)
            .Select(x => x.UsoCfdiClave)
            .ToListAsync())
        .Order(StringComparer.Ordinal)
        .ToList();
}
