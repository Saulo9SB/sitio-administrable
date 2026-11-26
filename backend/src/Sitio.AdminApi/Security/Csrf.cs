using Microsoft.AspNetCore.Antiforgery;

namespace Sitio.AdminApi.Security;

/// <summary>
/// SEC-012: protección CSRF para la SPA con el patrón "cookie legible + encabezado". La API deja en
/// la cookie <c>XSRF-TOKEN</c> (no HttpOnly) un token ligado a la sesión; el admin-web lo copia al
/// encabezado <c>X-XSRF-TOKEN</c>. Un formulario de otro sitio no puede leer la cookie ni poner el
/// encabezado, así que sus POST/PUT/PATCH/DELETE responden 400.
/// </summary>
public static class Csrf
{
    public const string CookieLegible = "XSRF-TOKEN";
    public const string Encabezado = "X-XSRF-TOKEN";

    /// <summary>El login no lleva token (aún no hay sesión); lo protegen SameSite=Strict y el rate limit.</summary>
    private static readonly string[] Excluidas = ["/api/admin/auth/login"];

    public static IServiceCollection AddSitioCsrf(this IServiceCollection services) =>
        services.AddAntiforgery(o =>
        {
            o.HeaderName = Encabezado;
            o.Cookie.Name = "sitio.af";
            o.Cookie.HttpOnly = true;
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.Cookie.SameSite = SameSiteMode.Strict;
        });

    /// <summary>Genera el token de la sesión actual y lo deja en la cookie legible.</summary>
    public static void EmitirToken(HttpContext context, IAntiforgery antiforgery)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(antiforgery);
        var tokens = antiforgery.GetAndStoreTokens(context);
        context.Response.Cookies.Append(CookieLegible, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
        });
    }

    /// <summary>Middleware: valida el token en toda escritura bajo /api/admin (salvo el login).</summary>
    public static IApplicationBuilder UseSitioCsrf(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var path = context.Request.Path.Value ?? "";
        var escritura = !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method)
            && !HttpMethods.IsOptions(context.Request.Method);
        if (escritura && path.StartsWith(Errors.AdminEndpoints.Prefix + "/", StringComparison.Ordinal)
            && !Excluidas.Contains(path, StringComparer.OrdinalIgnoreCase)
            && context.User.Identity?.IsAuthenticated == true)
        {
            var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
            try
            {
                await antiforgery.ValidateRequestAsync(context).ConfigureAwait(false);
            }
            catch (AntiforgeryValidationException)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "La petición no es válida.",
                    detail: "Falta o no es válido el token de seguridad (X-XSRF-TOKEN). Recarga la página.",
                    extensions: new Dictionary<string, object?> { ["code"] = "csrf_invalido" }).ExecuteAsync(context).ConfigureAwait(false);
                return;
            }
        }

        await next(context).ConfigureAwait(false);
    });
}
