using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>INF-015: GET /health.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class HealthTests(PostgreSqlFixture db)
{
    [Fact]
    public async Task Health_is_200_Healthy_when_database_is_up()
    {
        using var factory = AdminApiFactory.With(db.ConnectionString);
        using var client = factory.CreateHttpsClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative));
        var body = await HealthReader.ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body.GetProperty("status").GetString());
        Assert.Equal("Healthy", body.GetProperty("components").GetProperty("database").GetProperty("status").GetString());
    }
}

[Trait("Category", "Api")]
public class HealthWithDatabaseDownTests
{
    public static TheoryData<string, string> DownDatabases => new()
    {
        // Puerto cerrado: la conexión se rechaza de inmediato.
        { "rechazada", "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=30" },
        // IP que no responde: sin el timeout del chequeo esperaría 30 s.
        { "sin respuesta", "Host=10.255.255.1;Port=5432;Database=x;Username=x;Password=x;Timeout=30" },
    };

    [Theory]
    [MemberData(nameof(DownDatabases))]
    public async Task Health_is_503_with_component_detail_in_under_5_seconds(string scenario, string connectionString)
    {
        using var factory = AdminApiFactory.With(connectionString);
        using var client = factory.CreateHttpsClient();
        _ = await client.GetAsync(new Uri("/no-existe", UriKind.Relative)); // arranca la app fuera del cronómetro

        var watch = Stopwatch.StartNew();
        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative));
        watch.Stop();
        var body = await HealthReader.ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"{scenario}: tardó {watch.Elapsed.TotalSeconds:0.0} s");
        Assert.Equal("Unhealthy", body.GetProperty("components").GetProperty("database").GetProperty("status").GetString());
        // No se filtran detalles internos (cadena de conexión, mensajes de excepción).
        var raw = body.GetRawText();
        Assert.DoesNotContain("Password", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Exception", raw, StringComparison.OrdinalIgnoreCase);
    }
}

internal static class HealthReader
{
    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }
}
