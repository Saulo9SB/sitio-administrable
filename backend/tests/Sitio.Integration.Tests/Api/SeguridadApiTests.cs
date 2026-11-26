using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Sitio.AdminApi.Cli;
using Sitio.AdminApi.Security;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>SEC-003 (contraseñas), SEC-005 (MFA), SEC-007 (permisos) y SEC-012 (CSRF).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class SeguridadApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Admin = "/api/admin";

    private static string CorreoUnico() => $"s{Guid.NewGuid():N}"[..12] + "@sitio.test";

    private async Task<Guid> SucursalAsync()
    {
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var letras = new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]);
        var empresa = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = "S" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), razonSocial = "EMPRESA SEGURIDAD", tipoPersona = "moral",
            rfc = letras + FechaHomoclaveRfc(), regimenFiscal = "601", regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        return (await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa.GetProperty("id").GetGuid()}/sucursales", new { abreviatura = "CENTRO", nombre = "Centro" }), HttpStatusCode.Created))
            .GetProperty("id").GetGuid();
    }

    private async Task<HttpClient> VendedorAsync()
    {
        var correo = CorreoUnico();
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: false, sucursalId: await SucursalAsync());
        var http = ClienteAnonimo(Factory);
        UsarTokenCsrf(http, await http.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin }));
        return http;
    }

    // ---- SEC-007 ----

    [Fact]
    public async Task Seller_can_read_brands_but_not_change_store_settings_or_read_audit()
    {
        using var vendedor = await VendedorAsync();

        Assert.Equal(HttpStatusCode.OK, (await vendedor.GetAsync($"{Admin}/marcas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await vendedor.PostAsJsonAsync($"{Admin}/marcas", new { nombre = "No debe" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await vendedor.GetAsync($"{Admin}/store-settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await vendedor.GetAsync($"{Admin}/audit")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await vendedor.GetAsync($"{Admin}/tema")).StatusCode);
    }

    [Fact]
    public void Every_admin_endpoint_has_a_permission_or_is_session_only()
    {
        var sinRegla = Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => ("/" + e.RoutePattern.RawText!.TrimStart('/')).StartsWith(Admin + "/", StringComparison.Ordinal))
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["*"]).Select(m => (Metodo: m, Ruta: "/" + e.RoutePattern.RawText!.TrimStart('/'), Endpoint: e)))
            .Where(x => !PermisosPorRuta.EsSoloSesion(x.Metodo, x.Ruta)
                && !x.Endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Policy?.StartsWith(PermisosPorRuta.PrefijoPolitica, StringComparison.Ordinal) == true))
            .Select(x => $"{x.Metodo} {x.Ruta}")
            .ToList();

        Assert.True(sinRegla.Count == 0, "Endpoints sin permiso en PermisosPorRuta: " + string.Join(", ", sinRegla));
    }

    // ---- SEC-012 ----

    [Fact]
    public async Task Write_without_csrf_header_returns_400_and_with_header_is_processed()
    {
        using var sinEncabezado = await ClienteConSesionAsync(Factory);
        sinEncabezado.DefaultRequestHeaders.Remove(Csrf.Encabezado);

        var rechazo = await JsonAsync(await sinEncabezado.PostAsJsonAsync($"{Admin}/marcas", new { nombre = Unico("Sin token") }), HttpStatusCode.BadRequest);
        Assert.Equal("csrf_invalido", rechazo.GetProperty("code").GetString());

        await JsonAsync(await PostAsync($"{Admin}/marcas", new { nombre = Unico("Con token") }), HttpStatusCode.Created);
    }

    [Fact]
    public async Task Reads_do_not_need_the_csrf_header()
    {
        using var http = await ClienteConSesionAsync(Factory);
        http.DefaultRequestHeaders.Remove(Csrf.Encabezado);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"{Admin}/marcas")).StatusCode);
    }

    // ---- SEC-003 ----

    [Fact]
    public async Task Temporary_password_only_allows_changing_it()
    {
        var correo = CorreoUnico();
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: true);
        await ExecCommittedAsync($"UPDATE usuario SET debe_cambiar_contrasena = true WHERE email = '{correo}'");
        var http = ClienteAnonimo(Factory);
        UsarTokenCsrf(http, await http.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin }));

        var bloqueado = await JsonAsync(await http.GetAsync($"{Admin}/home"), HttpStatusCode.Forbidden);
        Assert.Equal(ContrasenaTemporal.Codigo, bloqueado.GetProperty("code").GetString());

        await AssertFieldErrorAsync(await http.PostAsJsonAsync($"{Admin}/auth/change-password", new { actual = ClaveAdmin, nueva = "abcdefghij" }), "nueva");

        var cambio = await http.PostAsJsonAsync($"{Admin}/auth/change-password", new { actual = ClaveAdmin, nueva = "Nueva-Clave-2027" });
        Assert.False((await JsonAsync(cambio, HttpStatusCode.OK)).GetProperty("debeCambiarContrasena").GetBoolean());
        UsarTokenCsrf(http, cambio);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"{Admin}/home")).StatusCode);
    }

    [Theory]
    [InlineData("corta1")]       // menos de 10
    [InlineData("1234567890")]   // sin letras
    [InlineData("abcdefghij")]   // sin números
    public async Task Weak_passwords_are_rejected(string nueva)
    {
        var correo = CorreoUnico();
        using var http = await ClienteConSesionAsync(Factory, correo);
        await AssertFieldErrorAsync(await http.PostAsJsonAsync($"{Admin}/auth/change-password", new { actual = ClaveAdmin, nueva }), "nueva");
    }

    // ---- SEC-005 ----

    /// <summary>TOTP RFC 6238 (SHA-1, 30 s, 6 dígitos), como el de una app de autenticación.</summary>
    private static string Totp(string claveBase32, DateTimeOffset ahora)
    {
        const string alfabeto = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(claveBase32.TrimEnd('=').ToUpperInvariant().Select(c => Convert.ToString(alfabeto.IndexOf(c), 2).PadLeft(5, '0')));
        var clave = Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2)).ToArray();
        var contador = BitConverter.GetBytes(ahora.ToUnixTimeSeconds() / 30);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(contador);
        }

#pragma warning disable CA5350 // TOTP usa HMAC-SHA1 por estándar (RFC 6238).
        var hash = HMACSHA1.HashData(clave, contador);
#pragma warning restore CA5350
        var offset = hash[^1] & 0x0F;
        var valor = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (valor % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    [Fact]
    public async Task Mfa_enrollment_requires_a_valid_code_and_then_login_needs_it()
    {
        var correo = CorreoUnico();
        using var http = await ClienteConSesionAsync(Factory, correo);

        var enrolamiento = await JsonAsync(await http.PostAsJsonAsync($"{Admin}/auth/mfa/enrolar", new { }), HttpStatusCode.OK);
        var clave = enrolamiento.GetProperty("claveCompartida").GetString()!;
        Assert.StartsWith("otpauth://totp/", enrolamiento.GetProperty("uriOtpauth").GetString(), StringComparison.Ordinal);

        await AssertFieldErrorAsync(await http.PostAsJsonAsync($"{Admin}/auth/mfa/verificar", new { codigo = "000000" }), "codigo");
        var me = await JsonAsync(await http.GetAsync($"{Admin}/auth/me"), HttpStatusCode.OK);
        Assert.False(me.GetProperty("mfaHabilitado").GetBoolean());

        var verificado = await JsonAsync(await http.PostAsJsonAsync($"{Admin}/auth/mfa/verificar", new { codigo = Totp(clave, DateTimeOffset.UtcNow) }), HttpStatusCode.OK);
        Assert.Equal(10, verificado.GetProperty("codigosRecuperacion").GetArrayLength());

        using var otra = ClienteAnonimo(Factory);
        var sinCodigo = await JsonAsync(await otra.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin }), HttpStatusCode.Unauthorized);
        Assert.Equal("mfa_requerido", sinCodigo.GetProperty("code").GetString());

        var conCodigo = await otra.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin, codigo = Totp(clave, DateTimeOffset.UtcNow) });
        Assert.Equal(HttpStatusCode.OK, conCodigo.StatusCode);
    }
}

/// <summary>SEC-004: comando de instalación del primer Administrador (en su propio esquema, sin usuarios).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class SeedAdminTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    [Fact]
    public async Task Without_parameters_prints_usage_and_fails()
    {
        using var api = AdminApiFactory.With(Db.ConnectionString);
        using var salida = new StringWriter();
        Assert.Equal(SeedAdmin.UsoIncorrecto, await SeedAdmin.EjecutarAsync([SeedAdmin.Comando], api.Services, salida, () => "x"));
        Assert.Contains("Uso:", salida.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Creates_the_first_admin_with_temporary_password_and_then_does_nothing()
    {
        using var api = AdminApiFactory.With(Db.ConnectionString);
        string[] args = [SeedAdmin.Comando, "--email", "duena@negocio.mx", "--name", "Ana López"];

        using var primera = new StringWriter();
        Assert.Equal(SeedAdmin.Ok, await SeedAdmin.EjecutarAsync(args, api.Services, primera, () => "Temporal-2026"));

        await InRollbackAsync(async sql => Assert.True(await sql.ScalarAsync<bool>(
            "SELECT debe_cambiar_contrasena FROM usuario u JOIN rol r ON r.id = u.rol_id WHERE r.es_sistema AND u.email = 'duena@negocio.mx'")));

        using var segunda = new StringWriter();
        Assert.Equal(SeedAdmin.Ok, await SeedAdmin.EjecutarAsync(args, api.Services, segunda, () => "Otra-Clave-2026"));
        Assert.Contains("Ya existe un Administrador", segunda.ToString(), StringComparison.Ordinal);
    }
}
