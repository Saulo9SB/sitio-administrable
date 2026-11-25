namespace Sitio.AdminApi.Security;

/// <summary>
/// Encabezados de seguridad para una API JSON (SEC-011). HSTS lo agrega
/// <c>UseHsts()</c> fuera de Development.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            // La API solo devuelve JSON: no carga recursos ni se incrusta en marcos.
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            headers["Cross-Origin-Resource-Policy"] = "same-site";
            return Task.CompletedTask;
        });

        return next(context);
    }
}
