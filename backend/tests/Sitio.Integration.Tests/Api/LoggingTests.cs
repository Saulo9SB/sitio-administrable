using System.Net.Http.Json;
using Serilog.Events;
using Serilog.Parsing;
using Sitio.AdminApi.Logging;

namespace Sitio.Integration.Tests.Api;

/// <summary>INF-014: logs estructurados, correlation id y enmascarado de secretos.</summary>
[Trait("Category", "Api")]
public class LoggingTests
{
    private const string Password = "S3cr3to-NoDebeVerse!";

    [Fact]
    public async Task Request_log_has_correlation_id_user_route_and_never_the_password()
    {
        using var factory = AdminApiFactory.WithoutDatabase();
        using var client = factory.CreateHttpsClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = "admin@example.com", password = Password }),
        };
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, "prueba-123");

        using var response = await client.SendAsync(request);

        Assert.Equal("prueba-123", response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single());
        var requestLog = await factory.Logs.WaitForAsync(e => e.Properties.ContainsKey("RequestPath"));
        Assert.Equal("\"prueba-123\"", requestLog.Properties[CorrelationIdMiddleware.PropertyName].ToString());
        Assert.Equal("\"/api/auth/login\"", requestLog.Properties["RequestPath"].ToString());
        Assert.Equal("\"anónimo\"", requestLog.Properties["User"].ToString());
        Assert.True(requestLog.Properties.ContainsKey("Route"));
        Assert.DoesNotContain(Password, factory.Logs.AllText(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("tiene espacios")]
    [InlineData("salto\nde-linea")]
    [InlineData("demasiado-largo-0123456789012345678901234567890123456789012345678901234567890")]
    public void Invalid_or_missing_correlation_id_is_replaced_by_a_new_one(string? received)
    {
        var resolved = CorrelationIdMiddleware.Resolve(received);

        Assert.NotEqual(received, resolved);
        Assert.Matches("^[0-9a-f]{32}$", resolved);
    }

    [Theory]
    [InlineData("abc-123")]
    [InlineData("0f8fad5b.d9cb_469f")]
    public void Valid_correlation_id_is_kept(string received) =>
        Assert.Equal(received, CorrelationIdMiddleware.Resolve(received));
}

/// <summary>Pruebas unitarias del enmascarado (SensitiveDataEnricher).</summary>
[Trait("Category", "Api")]
public class SensitiveDataEnricherTests
{
    [Theory]
    [InlineData("Password")]
    [InlineData("password")]
    [InlineData("NewPassword")]
    [InlineData("contraseña")]
    [InlineData("AccessToken")]
    [InlineData("refresh_token")]
    [InlineData("ClientSecret")]
    [InlineData("Authorization")]
    [InlineData("Cookie")]
    [InlineData("X-Api-Key")]
    public void Sensitive_names_are_detected(string name) => Assert.True(SensitiveDataEnricher.IsSensitive(name));

    [Theory]
    [InlineData("Email")]
    [InlineData("RequestPath")]
    [InlineData("StatusCode")]
    [InlineData("CorrelationId")]
    public void Regular_names_are_not_masked(string name) => Assert.False(SensitiveDataEnricher.IsSensitive(name));

    [Fact]
    public void Masks_top_level_nested_dictionary_and_list_values()
    {
        var logEvent = new LogEvent(DateTimeOffset.UtcNow, LogEventLevel.Information, null, new MessageTemplate([]),
        [
            new LogEventProperty("Password", new ScalarValue("top-secret")),
            new LogEventProperty("Email", new ScalarValue("a@b.com")),
            new LogEventProperty("Login", new StructureValue(
            [
                new LogEventProperty("User", new ScalarValue("admin")),
                new LogEventProperty("Token", new ScalarValue("tok-123")),
            ])),
            new LogEventProperty("Headers", new DictionaryValue(
            [
                new(new ScalarValue("Authorization"), new ScalarValue("Bearer abc")),
                new(new ScalarValue("Accept"), new ScalarValue("application/json")),
            ])),
            new LogEventProperty("Items", new SequenceValue(
            [
                new StructureValue([new LogEventProperty("ApiKey", new ScalarValue("k-1"))]),
            ])),
        ]);

        new SensitiveDataEnricher().Enrich(logEvent, null!);

        var text = string.Join(" ", logEvent.Properties.Select(p => $"{p.Key}={p.Value}"));
        foreach (var secret in new[] { "top-secret", "tok-123", "Bearer abc", "k-1" })
        {
            Assert.DoesNotContain(secret, text, StringComparison.Ordinal);
        }

        Assert.Contains("a@b.com", text, StringComparison.Ordinal);
        Assert.Contains("admin", text, StringComparison.Ordinal);
        Assert.Contains("application/json", text, StringComparison.Ordinal);
        Assert.Equal($"\"{SensitiveDataEnricher.Mask}\"", logEvent.Properties["Password"].ToString());
    }
}
