using System.Net;
using System.Net.Http.Json;
using Sitio.AdminApi.Security;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-003, API-004, API-007, SEC-006 (MFA obligatorio), SEC-008 (revalidación) y SEC-010 (invalidar sesiones).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class UsuariosRolesApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Admin = "/api/admin";

    private static readonly string[] Desconocido = ["naves.despegar"];
    private static readonly string[] PedidosRepetido = ["pedidos.ver", "pedidos.ver"];
    private static readonly string[] SoloProductos = ["productos.ver"];
    private static readonly string[] SoloPedidos = ["pedidos.ver"];

    private static string CorreoUnico() => $"r{Guid.NewGuid():N}"[..12] + "@sitio.test";

    private async Task<Guid> SucursalAsync()
    {
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var letras = new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]);
        var empresa = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = "U" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), razonSocial = "EMPRESA USUARIOS", tipoPersona = "moral",
            rfc = letras + FechaHomoclaveRfc(), regimenFiscal = "601", regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        return (await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa.GetProperty("id").GetGuid()}/sucursales", new { abreviatura = "CENTRO", nombre = "Centro" }), HttpStatusCode.Created))
            .GetProperty("id").GetGuid();
    }

    private async Task<Guid> RolAsync(string nombre) =>
        (await JsonAsync(await Client.GetAsync($"{Admin}/roles"), HttpStatusCode.OK)).EnumerateArray()
            .Single(r => r.GetProperty("nombre").GetString() == nombre).GetProperty("id").GetGuid();

    private async Task<HttpClient> EntrarAsync(string correo, string clave)
    {
        var http = ClienteAnonimo(Factory);
        var login = await http.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = clave });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        UsarTokenCsrf(http, login);
        return http;
    }

    // ---- API-004 / API-003 ----

    [Fact]
    public async Task Creating_a_user_returns_a_temporary_password_once_and_it_must_be_changed()
    {
        var correo = CorreoUnico();
        var creado = await JsonAsync(await PostAsync($"{Admin}/users", new
        {
            nombre = "Vendedora Centro", correo, rolId = await RolAsync("Vendedor"), sucursalId = await SucursalAsync(),
        }), HttpStatusCode.Created);

        var temporal = creado.GetProperty("contrasenaTemporal").GetString()!;
        Assert.True(creado.GetProperty("usuario").GetProperty("debeCambiarContrasena").GetBoolean());
        Assert.Matches("^(?=.*[A-Za-z])(?=.*[0-9]).{12}$", temporal);

        using var http = await EntrarAsync(correo, temporal);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync($"{Admin}/marcas")).StatusCode);

        var lista = await JsonAsync(await Client.GetAsync($"{Admin}/users?q={correo}"), HttpStatusCode.OK);
        var fila = Assert.Single(lista.GetProperty("items").EnumerateArray());
        Assert.Equal("Vendedor", fila.GetProperty("rol").GetProperty("nombre").GetString());
        Assert.Equal("Centro", fila.GetProperty("sucursal").GetProperty("nombre").GetString());
        Assert.NotEqual(System.Text.Json.JsonValueKind.Null, fila.GetProperty("ultimoAcceso").ValueKind);
    }

    [Fact]
    public async Task Duplicate_email_returns_409()
    {
        var correo = CorreoUnico();
        var datos = new { nombre = "Persona", correo, rolId = await RolAsync("Administrador") };
        await JsonAsync(await PostAsync($"{Admin}/users", datos), HttpStatusCode.Created);
        await AssertConflictAsync(await PostAsync($"{Admin}/users", datos), "email_duplicado");
    }

    [Fact]
    public async Task Non_admin_without_branch_returns_400_on_sucursalId() => await AssertFieldErrorAsync(
        await PostAsync($"{Admin}/users", new { nombre = "Sin sucursal", correo = CorreoUnico(), rolId = await RolAsync("Almacenista") }),
        "sucursalId");

    // ---- API-007 ----

    [Fact]
    public async Task Admin_role_is_protected()
    {
        var admin = await RolAsync("Administrador");
        await AssertConflictAsync(await PutAsync($"{Admin}/roles/{admin}", new { nombre = "Jefe" }), "rol_protegido");
        await AssertConflictAsync(await PutAsync($"{Admin}/roles/{admin}/permissions", new { permisos = Array.Empty<string>() }), "rol_protegido");
        await AssertConflictAsync(await Client.DeleteAsync($"{Admin}/roles/{admin}"), "rol_protegido");
    }

    [Fact]
    public async Task Roles_can_be_created_with_known_permissions_only()
    {
        await AssertFieldErrorAsync(await PostAsync($"{Admin}/roles", new { nombre = Unico("Cajero"), permisos = Desconocido }), "permisos");
        var rol = await JsonAsync(await PostAsync($"{Admin}/roles", new { nombre = Unico("Cajero"), permisos = PedidosRepetido }), HttpStatusCode.Created);
        Assert.Equal(["pedidos.ver"], rol.GetProperty("permisos").EnumerateArray().Select(p => p.GetString()));
    }

    // ---- SEC-010 / SEC-008 ----

    [Fact]
    public async Task Changing_role_permissions_closes_its_users_sessions()
    {
        var rol = await JsonAsync(await PostAsync($"{Admin}/roles", new { nombre = Unico("Consulta"), permisos = SoloProductos }), HttpStatusCode.Created);
        var correo = CorreoUnico();
        var creado = await JsonAsync(await PostAsync($"{Admin}/users", new
        {
            nombre = "Consulta", correo, rolId = rol.GetProperty("id").GetGuid(), sucursalId = await SucursalAsync(),
        }), HttpStatusCode.Created);
        await ExecCommittedAsync($"UPDATE usuario SET debe_cambiar_contrasena = false WHERE email = '{correo}'");
        using var http = await EntrarAsync(correo, creado.GetProperty("contrasenaTemporal").GetString()!);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"{Admin}/marcas")).StatusCode);

        await JsonAsync(await PutAsync($"{Admin}/roles/{rol.GetProperty("id").GetGuid()}/permissions", new { permisos = SoloPedidos }), HttpStatusCode.OK);

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync($"{Admin}/marcas")).StatusCode);
    }

    [Fact]
    public async Task Deactivated_user_loses_access_on_the_next_request()
    {
        var correo = CorreoUnico();
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: true);
        using var http = await EntrarAsync(correo, ClaveAdmin);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"{Admin}/home")).StatusCode);

        await ExecCommittedAsync($"UPDATE usuario SET activo = false WHERE email = '{correo}'");

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync($"{Admin}/home")).StatusCode);
    }

    [Fact]
    public async Task Role_change_in_the_database_applies_on_the_next_request()
    {
        var correo = CorreoUnico();
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: true);
        using var http = await EntrarAsync(correo, ClaveAdmin);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"{Admin}/store-settings")).StatusCode);

        // Pasa a Vendedor con sucursal directo en la BD: la cookie no cambia, pero los permisos sí.
        var sucursal = await SucursalAsync();
        await ExecCommittedAsync($"UPDATE usuario SET rol_id = md5('rol:vendedor')::uuid, sucursal_id = '{sucursal}' WHERE email = '{correo}'");

        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync($"{Admin}/store-settings")).StatusCode);
    }

    // ---- SEC-006 ----

    [Fact]
    public void Mfa_is_optional_by_default()
    {
        // D-56: la verificación en dos pasos es opcional; solo se exige si se configura.
        Assert.False(new OpcionesSesion().MfaObligatorioAdministrador);
    }

    [Fact]
    public async Task Admin_without_mfa_can_work_when_mfa_is_optional()
    {
        using var api = AdminApiFactory.With(Db.ConnectionString, mfaObligatorio: false);
        var correo = CorreoUnico();
        await AsegurarUsuarioAsync(api, correo, ClaveAdmin, esAdministrador: true);
        using var http = ClienteAnonimo(api);
        var login = await http.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin });
        UsarTokenCsrf(http, login);

        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"{Admin}/home")).StatusCode);

        // El módulo de seguridad sigue disponible para activarla cuando quiera.
        var enrolar = await http.PostAsJsonAsync($"{Admin}/auth/mfa/enrolar", new { });
        Assert.Equal(HttpStatusCode.OK, enrolar.StatusCode);
    }

    [Fact]
    public async Task Admin_without_mfa_can_only_enroll_when_mfa_is_mandatory()
    {
        using var api = AdminApiFactory.With(Db.ConnectionString, mfaObligatorio: true);
        var correo = CorreoUnico();
        await AsegurarUsuarioAsync(api, correo, ClaveAdmin, esAdministrador: true);
        using var http = ClienteAnonimo(api);
        var login = await http.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin });
        UsarTokenCsrf(http, login);

        var bloqueado = await JsonAsync(await http.GetAsync($"{Admin}/home"), HttpStatusCode.Forbidden);
        Assert.Equal(MfaObligatorio.Codigo, bloqueado.GetProperty("code").GetString());

        var enrolar = await http.PostAsJsonAsync($"{Admin}/auth/mfa/enrolar", new { });
        Assert.Equal(HttpStatusCode.OK, enrolar.StatusCode);
    }
}
