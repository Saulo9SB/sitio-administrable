using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sitio.Infrastructure;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-009: catálogos c_ClaveProdServ/c_ClaveUnidad y búsqueda trigram.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class CatalogosClaveSatTests(PostgreSqlFixture db) : IAsyncLifetime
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
    public async Task Loads_initial_units_and_product_keys()
    {
        Assert.Equal(9, await context.ClavesUnidad.CountAsync());
        Assert.Equal(5, await context.ClavesProdServ.CountAsync());
        Assert.Equal("Pieza", await context.ClavesUnidad.Where(x => x.Clave == "H87").Select(x => x.Nombre).SingleAsync());
        Assert.Equal("Herramientas manuales", await context.ClavesProdServ.Where(x => x.Clave == "27111600").Select(x => x.Descripcion).SingleAsync());
    }

    [Fact]
    public async Task Rejects_invalid_keys_and_blank_descriptions()
    {
        await AssertViolationAsync("ck_sat_clave_prod_serv_clave",
            "INSERT INTO sat_clave_prod_serv (clave, descripcion, activa) VALUES ('ABC', 'Clave inválida', true)");
        await AssertViolationAsync("ck_sat_clave_unidad_nombre",
            "INSERT INTO sat_clave_unidad (clave, nombre, simbolo, activa) VALUES ('ZZZ', ' ', NULL, true)");
    }

    [Fact]
    public async Task Trigram_indexes_exist_and_search_is_idempotent()
    {
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        await connection.OpenAsync();

        await using var indexes = new NpgsqlCommand(
            "SELECT indexname FROM pg_indexes WHERE tablename IN ('sat_clave_prod_serv','sat_clave_unidad') AND indexname LIKE '%trgm'", connection);
        await using var reader = await indexes.ExecuteReaderAsync();
        var names = new List<string>();
        while (await reader.ReadAsync()) names.Add(reader.GetString(0));
        Assert.Contains("ix_sat_clave_prod_serv_descripcion_trgm", names);
        Assert.Contains("ix_sat_clave_unidad_nombre_trgm", names);

        var countBefore = await context.ClavesProdServ.CountAsync();
        await context.Database.ExecuteSqlRawAsync(Sitio.Infrastructure.Persistence.Seeds.CatalogosClaveSatSeed.UpsertSql());
        await context.Database.ExecuteSqlRawAsync(Sitio.Infrastructure.Persistence.Seeds.CatalogosClaveSatSeed.UpsertSql());
        Assert.Equal(countBefore, await context.ClavesProdServ.CountAsync());
    }

    private async Task AssertViolationAsync(string constraint, string sql)
    {
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        var ex = await Assert.ThrowsAsync<PostgresException>(async () => await command.ExecuteNonQueryAsync());
        Assert.Equal(constraint, ex.ConstraintName);
        await transaction.RollbackAsync();
    }
}
