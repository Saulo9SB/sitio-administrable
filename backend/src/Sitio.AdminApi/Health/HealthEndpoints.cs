using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Sitio.AdminApi.Health;

/// <summary>
/// GET /health (INF-015): 200 "Healthy" si todo responde, 503 con el estado de cada
/// componente si alguno falla. No expone mensajes de excepción ni cadenas de conexión.
/// </summary>
public static class HealthEndpoints
{
    public const string Path = "/health";

    /// <summary>Tiempo máximo por componente: con la BD caída, /health responde en menos de 5 s.</summary>
    public static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(3);

    public static IServiceCollection AddSitioHealthChecks(this IServiceCollection services, string connectionString)
    {
        services.AddHealthChecks()
            .AddNpgSql(connectionString, name: "database", timeout: CheckTimeout, tags: ["db"]);

        // El chequeo de R2 se agrega con el servicio de almacenamiento (API-015), cuando
        // exista el bucket y sus llaves (INF-013). Mientras tanto /health solo revisa la BD.
        return services;
    }

    public static IEndpointConventionBuilder MapSitioHealthChecks(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapHealthChecks(Path, new HealthCheckOptions
        {
            ResponseWriter = WriteResponseAsync,
            ResultStatusCodes =
            {
                [HealthStatus.Healthy] = StatusCodes.Status200OK,
                [HealthStatus.Degraded] = StatusCodes.Status200OK,
                [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
            },
        });

    private static Task WriteResponseAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.Headers.CacheControl = "no-store";

        var body = new
        {
            status = report.Status.ToString(),
            totalMs = (int)report.TotalDuration.TotalMilliseconds,
            components = report.Entries.ToDictionary(
                e => e.Key,
                e => new { status = e.Value.Status.ToString(), durationMs = (int)e.Value.Duration.TotalMilliseconds }),
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(body));
    }
}
