using Npgsql;

namespace Sitio.Integration.Tests.Database;

/// <summary>
/// Usa el PostgreSQL local indicado en la variable de entorno <c>SITIO_TEST_DB</c>.
/// Cada corrida crea un esquema propio (<c>test_xxxxxxxx</c>) y lo borra al terminar,
/// así las pruebas no ensucian <c>public</c> ni chocan entre corridas.
/// </summary>
public sealed class PostgreSqlFixture : IAsyncLifetime
{
    public const string EnvironmentVariable = "SITIO_TEST_DB";

    private readonly string _baseConnectionString;

    public PostgreSqlFixture()
    {
        _baseConnectionString = Environment.GetEnvironmentVariable(EnvironmentVariable)
            ?? throw new InvalidOperationException(
                $"Define la variable de entorno {EnvironmentVariable} con la cadena de conexión " +
                "del PostgreSQL local (ver backend/README.md).");

        Schema = $"test_{Guid.NewGuid():N}"[..13];
        ConnectionString = new NpgsqlConnectionStringBuilder(_baseConnectionString)
        {
            SearchPath = $"{Schema},public",
        }.ConnectionString;
    }

    /// <summary>Esquema temporal de esta corrida.</summary>
    public string Schema { get; }

    /// <summary>Cadena de conexión con <c>search_path</c> apuntando al esquema temporal.</summary>
    public string ConnectionString { get; }

    public async Task InitializeAsync() => await ExecuteAsync($"CREATE SCHEMA \"{Schema}\"");

    public async Task DisposeAsync() => await ExecuteAsync($"DROP SCHEMA IF EXISTS \"{Schema}\" CASCADE");

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_baseConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class PostgreSqlCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "PostgreSQL";
}
