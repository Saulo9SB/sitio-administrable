using Npgsql;

namespace Sitio.Integration.Tests.Database;

/// <summary>
/// Verifica que la BD local sirve para el proyecto: conecta, usa el esquema temporal,
/// se comporta como PostgreSQL estándar (no modo Oracle de EDB) y tiene las extensiones.
/// </summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class LocalDatabaseTests(PostgreSqlFixture db)
{
    [Fact]
    public async Task Database_accepts_queries_in_temporary_schema()
    {
        Assert.Equal(db.Schema, await ScalarAsync<string>("SELECT current_schema()"));
    }

    [Fact]
    public async Task Date_type_is_standard_date_not_oracle_timestamp()
    {
        Assert.Equal("date", await ScalarAsync<string>("SELECT pg_typeof(DATE '2026-01-01')::text"));
    }

    [Fact]
    public async Task Concatenating_null_returns_null_as_in_standard_postgresql()
    {
        Assert.True(await ScalarAsync<bool>("SELECT (NULL::text || 'x') IS NULL"));
    }

    [Theory]
    [InlineData("unaccent")]
    [InlineData("pg_trgm")]
    [InlineData("pgcrypto")]
    public async Task Required_extension_is_installed(string extension)
    {
        var installed = await ScalarAsync<long>(
            $"SELECT count(*) FROM pg_extension WHERE extname = '{extension}'");

        Assert.True(installed == 1,
            $"Falta la extensión {extension}. Un superusuario debe ejecutar db/setup-local.sql.");
    }

    private async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync())!;
    }
}
