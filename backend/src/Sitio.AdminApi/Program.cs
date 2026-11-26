using FluentValidation;
using Serilog;
using Serilog.Core;
using Serilog.Formatting.Compact;
using Sitio.AdminApi.Cli;
using Sitio.AdminApi.Errors;
using Sitio.AdminApi.Health;
using Sitio.AdminApi.Logging;
using Sitio.AdminApi.Modules;
using Sitio.AdminApi.Security;
using Sitio.Application.Common;
using Sitio.Infrastructure;
using Sitio.Infrastructure.Almacenamiento;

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
builder.Services.AddScoped<IFiltroSucursal, FiltroSucursalHttp>(); // SEC-009: filtro por sucursal
builder.Services.AddInfrastructure(connectionString);
builder.Services.AddAlmacenamiento(builder.Configuration);
builder.Services.AddSitioHealthChecks(connectionString!);

// ---- Sesión (SEC-001/SEC-002): Identity con cookie segura, bloqueo y límite de intentos de login.
builder.Services.AddSitioAutenticacion(builder.Configuration);
builder.Services.AddSitioCsrf(); // SEC-012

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

// SEC-004: `dotnet run -- seed-admin --email … --name …` crea el primer Administrador y termina.
if (SeedAdmin.EsComando(args))
{
    return await SeedAdmin.EjecutarAsync(args, app.Services, Console.Out, SeedAdmin.LeerClaveDeConsola).ConfigureAwait(false);
}

// DB-010: `dotnet run -- importar-sepomex --archivo CPdescarga.txt` carga el catálogo de códigos postales y termina.
if (ImportarSepomex.EsComando(args))
{
    return await ImportarSepomex.EjecutarAsync(args, app.Services, Console.Out).ConfigureAwait(false);
}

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
app.UseAuthentication();
app.UseContrasenaTemporal(); // SEC-003: con contraseña temporal solo se puede cambiarla
app.UseMfaObligatorio();     // SEC-006: el Administrador sin MFA solo puede enrolarse
app.UseSitioCsrf();          // SEC-012: escrituras con X-XSRF-TOKEN
app.UseAuthorization();
app.UseRateLimiter();

app.MapSitioHealthChecks();
// /api/admin/*: cada módulo agrega aquí sus endpoints. Todo exige sesión (SEC-001) salvo el
// login, y cada ruta pide su permiso según Security/PermisosPorRuta (SEC-007).
app.MapAdminApi()
    .RequireAuthorization()
    .ConPermisosPorRuta()
    .MapAuth()
    .MapContenido()
    .MapConfiguracion()
    .MapCatalogos()
    .MapEmpresas()
    .MapSeccionesYRedes()
    .MapCategoriasMetodosAuditoria()
    .MapImagenes()
    .MapImagenesContenido()
    .MapLogos()
    .MapProductos()
    .MapProductoImagenes()
    .MapUsuariosRoles()
    .MapInventario()
    .MapCatalogosSat()
    .MapClientesZonas()
    .MapClientesEdicion()
    .MapClientesContactos()
    .MapContactosPendientes()
    .MapSucursalesEstado()
    .MapPedidos();

await app.RunAsync().ConfigureAwait(false);
return 0;

/// <summary>Punto de entrada expuesto para pruebas de integración (WebApplicationFactory).</summary>
public partial class Program;
