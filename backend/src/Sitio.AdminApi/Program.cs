using FluentValidation;
using Serilog;
using Serilog.Core;
using Serilog.Formatting.Compact;
using Sitio.AdminApi.Errors;
using Sitio.AdminApi.Health;
using Sitio.AdminApi.Logging;
using Sitio.AdminApi.Modules;
using Sitio.AdminApi.Security;
using Sitio.Application.Common;
using Sitio.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// ---- Logging (INF-014): JSON a consola, con correlation id, usuario y ruta; secretos enmascarados.
builder.Services.AddSerilog((services, logger) =>
{
    logger
        .ReadFrom.Configuration(builder.Configuration)
        .Enrich.FromLogContext()
        .Enrich.With<SensitiveDataEnricher>()
        .WriteTo.Console(new RenderedCompactJsonFormatter());

    // Destinos extra registrados en DI (las pruebas registran uno para inspeccionar los logs).
    foreach (var sink in services.GetServices<ILogEventSink>())
    {
        logger.WriteTo.Sink(sink);
    }
}, preserveStaticLogger: true); // cada app usa su propio logger, no el estático Log.Logger

// ---- Base de datos (DB-001): falla al arrancar con un mensaje claro si falta la cadena.
var connectionString = builder.Configuration.GetConnectionString(DependencyInjection.ConnectionStringName);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>(); // auditoría (DB-002): updated_by = usuario HTTP
builder.Services.AddInfrastructure(connectionString);
builder.Services.AddSitioHealthChecks(connectionString!);

// ---- CORS (SEC-011): solo los orígenes configurados (el admin-web).
const string AdminWebCorsPolicy = "admin-web";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy(AdminWebCorsPolicy, policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .WithExposedHeaders(CorrelationIdMiddleware.HeaderName)));

builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
});

// ---- Errores (API-001): ProblemDetails con el correlation id; validación con FluentValidation.
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    context.ProblemDetails.Instance = context.HttpContext.Request.Path;
    context.ProblemDetails.Extensions["correlationId"] = context.HttpContext.TraceIdentifier;
    context.ProblemDetails.Extensions.Remove("traceId");
});
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddValidatorsFromAssembly(typeof(Sitio.Application.AssemblyMarker).Assembly);

builder.Services.AddOpenApi();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages(); // 404/405 sin cuerpo → ProblemDetails
app.UseSerilogRequestLogging(options =>
{
    options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
    options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} → {StatusCode} en {Elapsed:0} ms";
    options.EnrichDiagnosticContext = (diagnostics, http) =>
    {
        diagnostics.Set("User", http.User.Identity?.IsAuthenticated == true ? http.User.Identity.Name : "anónimo");
        diagnostics.Set("Route", (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? http.Request.Path.Value);
    };
});
app.UseMiddleware<SecurityHeadersMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors(AdminWebCorsPolicy);

app.MapSitioHealthChecks();
// /api/admin/*: cada módulo agrega aquí sus endpoints.
// ⚠️ Aún sin autenticación: SEC-001/SEC-007 agregan RequireAuthorization a este grupo.
// Mientras tanto la API solo corre en localhost (sin despliegue hasta el final del proyecto).
app.MapAdminApi()
    .MapContenido()
    .MapConfiguracion()
    .MapCatalogos()
    .MapEmpresas()
    .MapSeccionesYRedes()
    .MapCategoriasMetodosAuditoria()
    .MapImagenes();

await app.RunAsync().ConfigureAwait(false);

/// <summary>Punto de entrada expuesto para pruebas de integración (WebApplicationFactory).</summary>
public partial class Program;
