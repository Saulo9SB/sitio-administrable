using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>
/// Colección aparte para las pruebas HTTP contra PostgreSQL: su propio esquema temporal, porque
/// los endpoints confirman sus cambios (no hay transacción que revertir) y no deben afectar a
/// las pruebas de esquema.
/// </summary>
[CollectionDefinition(Name)]
public sealed class PostgreSqlApiCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "PostgreSQL API";
}

/// <summary>
/// Base de las pruebas de endpoints con BD real: migra el esquema (vía <see cref="SchemaTestBase"/>)
/// y levanta la API en memoria apuntando a él. Cada prueba usa datos propios (nombres únicos) o
/// fija los campos que revisa, porque el estado se comparte dentro de la colección.
/// </summary>
public abstract class AdminApiDbTestBase(PostgreSqlFixture db) : SchemaTestBase(db), IDisposable
{
    private AdminApiFactory? factory;
    private HttpClient? client;

    protected HttpClient Client => client ??= (factory ??= AdminApiFactory.With(Db.ConnectionString)).CreateClient();

    public void Dispose()
    {
        client?.Dispose();
        factory?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Ejecuta SQL confirmado (autocommit), para preparar datos que la API debe ver.</summary>
    protected async Task ExecCommittedAsync(string sql)
    {
        await using var connection = new Npgsql.NpgsqlConnection(Db.ConnectionString);
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    protected static string Unico(string prefijo) => $"{prefijo} {Guid.NewGuid().ToString("N")[..8]}";

    protected static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode esperado)
    {
        ArgumentNullException.ThrowIfNull(response);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == esperado, $"Se esperaba {(int)esperado} y llegó {(int)response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement;
    }

    /// <summary>Comprueba un 400 con error en <paramref name="campo"/>.</summary>
    protected static async Task AssertFieldErrorAsync(HttpResponseMessage response, string campo)
    {
        var json = await JsonAsync(response, HttpStatusCode.BadRequest);
        Assert.True(json.GetProperty("errors").TryGetProperty(campo, out _), $"Sin error en '{campo}': {json}");
    }

    /// <summary>Comprueba un 409 con el <c>code</c> indicado.</summary>
    protected static async Task AssertConflictAsync(HttpResponseMessage response, string code)
    {
        var json = await JsonAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(code, json.GetProperty("code").GetString());
    }

    protected Task<HttpResponseMessage> PutAsync(string url, object body) => Client.PutAsJsonAsync(url, body);

    protected Task<HttpResponseMessage> PostAsync(string url, object body) => Client.PostAsJsonAsync(url, body);

    protected Task<HttpResponseMessage> PatchAsync(string url, object body) => Client.PatchAsJsonAsync(url, body);
}
