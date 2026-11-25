using System.Text.RegularExpressions;
using Serilog.Context;

namespace Sitio.AdminApi.Logging;

/// <summary>
/// Lee <c>X-Correlation-Id</c> (o genera uno), lo devuelve en la respuesta y lo agrega
/// a todos los logs de la petición como propiedad <c>CorrelationId</c>.
/// Un valor recibido solo se acepta si es corto y seguro (evita inyección en logs).
/// </summary>
public sealed partial class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";
    public const string PropertyName = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var correlationId = Resolve(context.Request.Headers[HeaderName].ToString());
        context.TraceIdentifier = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty(PropertyName, correlationId))
        {
            await next(context).ConfigureAwait(false);
        }
    }

    /// <summary>Usa el valor recibido si es válido; si no, genera uno nuevo.</summary>
    public static string Resolve(string? received) =>
        !string.IsNullOrEmpty(received) && SafeId().IsMatch(received)
            ? received
            : Guid.NewGuid().ToString("N");

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeId();
}
