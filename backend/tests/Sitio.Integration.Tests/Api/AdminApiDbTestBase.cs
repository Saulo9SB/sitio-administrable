using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>
/// Colección aparte para las pruebas HTTP contra PostgreSQL: su propio esquema temporal, porque
/// los endpoints confirman sus cambios (no hay transacción que revertir) y no deben afectar a
/// las pruebas de esquema.
/// </summary>
[CollectionDefinition(Name)]
public sealed class PostgreSqlApiCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "PostgreSQL API";
}

/// <summary>
/// Base de las pruebas de endpoints con BD real: migra el esquema (vía <see cref="SchemaTestBase"/>)
/// y levanta la API en memoria apuntando a él. Cada prueba usa datos propios (nombres únicos) o
/// fija los campos que revisa, porque el estado se comparte dentro de la colección.
/// </summary>
public abstract class AdminApiDbTestBase(PostgreSqlFixture db) : SchemaTestBase(db), IDisposable
{
    public const string CorreoAdmin = "admin.pruebas@sitio.test";
    public const string ClaveAdmin = "Prueba-Segura-2026!";

    private AdminApiFactory? factory;
    private HttpClient? client;

    protected AdminApiFactory Factory => factory ??= AdminApiFactory.With(Db.ConnectionString);

    /// <summary>Cliente HTTPS (la cookie de sesión es Secure) con sesión de Administrador (SEC-001).</summary>
    protected HttpClient Client => client ??= ClienteConSesionAsync(Factory).GetAwaiter().GetResult();

    /// <summary>Cliente HTTPS sin sesión, que guarda cookies.</summary>
    protected static HttpClient ClienteAnonimo(AdminApiFactory api) =>
        api.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true,
        });

    /// <summary>Crea (una vez por esquema) el Administrador de pruebas e inicia sesión con él.</summary>
    protected static async Task<HttpClient> ClienteConSesionAsync(AdminApiFactory api, string correo = CorreoAdmin, string clave = ClaveAdmin)
    {
        await AsegurarUsuarioAsync(api, correo, clave, esAdministrador: true);
        var http = ClienteAnonimo(api);
        var login = await http.PostAsJsonAsync("/api/admin/auth/login", new { correo, contrasena = clave });
        Assert.True(login.IsSuccessStatusCode, $"No se pudo iniciar sesión de prueba: {(int)login.StatusCode} {await login.Content.ReadAsStringAsync()}");
        UsarTokenCsrf(http, login);
        return http;
    }

    /// <summary>SEC-012: copia el token de la cookie XSRF-TOKEN de la respuesta al encabezado X-XSRF-TOKEN, como el admin-web.</summary>
    protected static void UsarTokenCsrf(HttpClient http, HttpResponseMessage respuesta)
    {
        var token = TokenCsrf(respuesta);
        Assert.False(string.IsNullOrEmpty(token), "La respuesta no emitió la cookie XSRF-TOKEN.");
        http.DefaultRequestHeaders.Remove(Sitio.AdminApi.Security.Csrf.Encabezado);
        http.DefaultRequestHeaders.Add(Sitio.AdminApi.Security.Csrf.Encabezado, token);
    }

    protected static string? TokenCsrf(HttpResponseMessage respuesta) =>
        respuesta.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.Where(c => c.StartsWith(Sitio.AdminApi.Security.Csrf.CookieLegible + "=", StringComparison.Ordinal))
                .Select(c => Uri.UnescapeDataString(c[(Sitio.AdminApi.Security.Csrf.CookieLegible.Length + 1)..].Split(';')[0]))
                .LastOrDefault()
            : null;

    /// <summary>Usuario de prueba con Identity (contraseña con hash real). Sin sucursal solo puede ser Administrador.</summary>
    protected static async Task AsegurarUsuarioAsync(AdminApiFactory api, string correo, string clave, bool esAdministrador, Guid? sucursalId = null, bool activo = true)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Sitio.Infrastructure.Identity.Usuario>>();
        if (await users.FindByEmailAsync(correo) is not null)
        {
            return;
        }

        var db = scope.ServiceProvider.GetRequiredService<Sitio.Infrastructure.Persistence.SitioDbContext>();
        var rol = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(
            db.Roles, r => esAdministrador ? r.EsSistema : r.Nombre == "Vendedor");
        var usuario = new Sitio.Infrastructure.Identity.Usuario
        {
            Nombre = "Persona de prueba", UserName = correo, Email = correo, RolId = rol.Id, SucursalId = sucursalId, Activo = activo,
        };
        var creado = await users.CreateAsync(usuario, clave);
        Assert.True(creado.Succeeded, string.Join("; ", creado.Errors.Select(e => e.Description)));
    }

    public void Dispose()
    {
        client?.Dispose();
        factory?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Ejecuta SQL confirmado (autocommit), para preparar datos que la API debe ver.</summary>
    protected async Task ExecCommittedAsync(string sql)
    {
        await using var connection = new Npgsql.NpgsqlConnection(Db.ConnectionString);
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Fecha y homoclave aleatorias para RFC de prueba: con solo 3 letras al azar y fecha fija, las
    /// empresas que crean todas las clases de la colección llegaban a repetir RFC (409 rfc_duplicado).
    /// </summary>
    protected static string FechaHomoclaveRfc() =>
        new DateTime(1960, 1, 1).AddDays(Random.Shared.Next(0, 23_000)).ToString("yyMMdd", System.Globalization.CultureInfo.InvariantCulture) + "AB1";

    protected static string Unico(string prefijo) => $"{prefijo} {Guid.NewGuid().ToString("N")[..8]}";

    protected static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode esperado)
    {
        ArgumentNullException.ThrowIfNull(response);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == esperado, $"Se esperaba {(int)esperado} y llegó {(int)response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement;
    }

    /// <summary>Comprueba un 400 con error en <paramref name="campo"/>.</summary>
    protected static async Task AssertFieldErrorAsync(HttpResponseMessage response, string campo)
    {
        var json = await JsonAsync(response, HttpStatusCode.BadRequest);
        Assert.True(json.GetProperty("errors").TryGetProperty(campo, out _), $"Sin error en '{campo}': {json}");
    }

    /// <summary>Comprueba un 409 con el <c>code</c> indicado.</summary>
    protected static async Task AssertConflictAsync(HttpResponseMessage response, string code)
    {
        var json = await JsonAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(code, json.GetProperty("code").GetString());
    }

    protected Task<HttpResponseMessage> PutAsync(string url, object body) => Client.PutAsJsonAsync(url, body);

    protected Task<HttpResponseMessage> PostAsync(string url, object body) => Client.PostAsJsonAsync(url, body);

    protected Task<HttpResponseMessage> PatchAsync(string url, object body) => Client.PatchAsJsonAsync(url, body);
}
