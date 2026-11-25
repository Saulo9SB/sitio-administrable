namespace Sitio.Integration.Tests.Api;

/// <summary>SEC-011: CORS restrictivo, HSTS y encabezados de seguridad.</summary>
[Trait("Category", "Api")]
public class SecurityHeadersTests
{
    private static readonly Uri AnyPath = new("/health", UriKind.Relative);

    [Fact]
    public async Task Allowed_origin_receives_cors_headers()
    {
        using var factory = AdminApiFactory.WithoutDatabase();
        using var client = factory.CreateHttpsClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, AnyPath);
        request.Headers.Add("Origin", AdminApiFactory.AllowedOrigin);

        using var response = await client.SendAsync(request);

        Assert.Equal(AdminApiFactory.AllowedOrigin, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Theory]
    [InlineData("https://sitio-malicioso.example")]
    [InlineData("http://localhost:3000")]
    [InlineData("http://localhost:5173.evil.example")]
    public async Task Unlisted_origin_does_not_receive_access_control_allow_origin(string origin)
    {
        using var factory = AdminApiFactory.WithoutDatabase();
        using var client = factory.CreateHttpsClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, AnyPath);
        request.Headers.Add("Origin", origin);

        using var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Preflight_from_unlisted_origin_is_not_allowed()
    {
        using var factory = AdminApiFactory.WithoutDatabase();
        using var client = factory.CreateHttpsClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, AnyPath);
        request.Headers.Add("Origin", "https://sitio-malicioso.example");
        request.Headers.Add("Access-Control-Request-Method", "DELETE");

        using var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Methods"));
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/ruta-que-no-existe")]
    public async Task Security_headers_are_present(string path)
    {
        using var factory = AdminApiFactory.WithoutDatabase();
        using var client = factory.CreateHttpsClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative));

        Assert.StartsWith("max-age=31536000", response.Headers.GetValues("Strict-Transport-Security").Single(), StringComparison.Ordinal);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
    }
}
