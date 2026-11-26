using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace Sitio.Integration.Tests.Api;

/// <summary>
/// Levanta la AdminApi en memoria con la configuración indicada.
/// Entorno "Testing" (no Development): se comporta como producción (HSTS, sin OpenAPI).
/// </summary>
public sealed class AdminApiFactory(IReadOnlyDictionary<string, string?> settings) : WebApplicationFactory<Program>
{
    /// <summary>Cadena que nunca se usa para conectar (puerto 1): para pruebas que no tocan la BD.</summary>
    public const string UnusedConnectionString = "Host=127.0.0.1;Port=1;Database=sin_uso;Username=sin_uso;Password=sin_uso";

    public const string AllowedOrigin = "http://localhost:5173";

    public CapturingSink Logs { get; } = new();

    /// <summary>Servicios extra solo para la prueba (p. ej. validadores de DTOs de prueba).</summary>
    public Action<IServiceCollection>? ExtraServices { get; init; }

    /// <summary>
    /// Endpoints solo para la prueba, montados al final del pipeline real de la API:
    /// pasan por el manejo de errores, logs y encabezados igual que los endpoints reales.
    /// </summary>
    public Action<IEndpointRouteBuilder>? TestEndpoints { get; init; }

    public static AdminApiFactory WithoutDatabase() => With(UnusedConnectionString);

    /// <summary>
    /// API con la BD indicada. El límite de login por IP (SEC-002) se sube para que las pruebas,
    /// que inician sesión una vez por prueba desde la misma IP, no reciban 429; la prueba del
    /// límite usa su propio valor.
    /// </summary>
    public static AdminApiFactory With(string? connectionString, int loginPorMinuto = 100_000, bool mfaObligatorio = false) => new(new Dictionary<string, string?>
    {
        ["ConnectionStrings:Sitio"] = connectionString,
        ["Cors:AllowedOrigins:0"] = AllowedOrigin,
        ["Auth:LoginPorMinuto"] = loginPorMinuto.ToString(System.Globalization.CultureInfo.InvariantCulture),
        // SEC-006 se prueba con su propia fábrica; las demás pruebas usan un Administrador sin MFA.
        ["Auth:MfaObligatorioAdministrador"] = mfaObligatorio ? "true" : "false",
    });

    /// <summary>Cliente HTTPS con un host que no es localhost (HSTS excluye localhost).</summary>
    public HttpClient CreateHttpsClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://admin-api.test") });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ILogEventSink>(Logs);
            ExtraServices?.Invoke(services);
            if (TestEndpoints is not null)
            {
                services.AddSingleton<IStartupFilter>(new TestEndpointsStartupFilter(TestEndpoints));
            }
        });
    }

    private sealed class TestEndpointsStartupFilter(Action<IEndpointRouteBuilder> map) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            // Si ninguna ruta real coincide, la petición llega a esta rama con su propio ruteo.
            app.UseRouting();
            app.UseEndpoints(map);
        };
    }
}

/// <summary>Guarda en memoria los logs emitidos por la API para inspeccionarlos.</summary>
public sealed class CapturingSink : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> events = new();

    public IReadOnlyCollection<LogEvent> Events => events;

    public void Emit(LogEvent logEvent) => events.Enqueue(logEvent);

    /// <summary>
    /// Espera (máx. 5 s) un log que cumpla la condición. Hace falta porque TestServer
    /// devuelve la respuesta antes de que el middleware de Serilog escriba el log de la petición.
    /// </summary>
    public async Task<LogEvent> WaitForAsync(Func<LogEvent, bool> predicate)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            var match = events.FirstOrDefault(predicate);
            if (match is not null)
            {
                return match;
            }

            await Task.Delay(20).ConfigureAwait(false);
        }

        throw new TimeoutException("No se emitió el log esperado en 5 s.");
    }

    /// <summary>Mensaje y propiedades de todos los logs, como texto, para buscar fugas.</summary>
    public string AllText() => string.Join(
        Environment.NewLine,
        events.Select(e => e.RenderMessage(System.Globalization.CultureInfo.InvariantCulture) + " " +
            string.Join(" ", e.Properties.Select(p => $"{p.Key}={p.Value}"))));
}
