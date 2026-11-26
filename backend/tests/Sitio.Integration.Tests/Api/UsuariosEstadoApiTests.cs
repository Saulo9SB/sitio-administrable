using System.Net;
using System.Net.Http.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-005 (desactivar y reactivar), API-006 (restablecer contraseña) y ADM-005 (sesión con sucursal).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class UsuariosEstadoApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Admin = "/api/admin";

    private static string CorreoUnico() => $"e{Guid.NewGuid():N}"[..12] + "@sitio.test";

    private async Task<Guid> IdDeAsync(string correo) =>
        Assert.Single((await JsonAsync(await Client.GetAsync($"{Admin}/users?q={correo}"), HttpStatusCode.OK)).GetProperty("items").EnumerateArray())
            .GetProperty("id").GetGuid();

    [Fact]
    public async Task Nobody_can_deactivate_themselves()
    {
        var yo = await IdDeAsync(CorreoAdmin);
        await AssertConflictAsync(await PostAsync($"{Admin}/users/{yo}/deactivate", new { }), "no_auto_desactivar");
    }

    private static readonly string[] GestionUsuarios = ["usuarios.ver", "usuarios.editar"];

    private async Task<Guid> SucursalAsync()
    {
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var letras = new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]);
        var empresa = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = "Q" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), razonSocial = "EMPRESA ESTADO", tipoPersona = "moral",
            rfc = letras + FechaHomoclaveRfc(), regimenFiscal = "601", regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        return (await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa.GetProperty("id").GetGuid()}/sucursales", new { abreviatura = "CENTRO", nombre = "Centro" }), HttpStatusCode.Created))
            .GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Last_active_admin_cannot_be_deactivated()
    {
        // Un gestor de usuarios (no Administrador) intenta desactivar al único Administrador activo.
        var rol = await JsonAsync(await PostAsync($"{Admin}/roles", new { nombre = Unico("Gestor"), permisos = GestionUsuarios }), HttpStatusCode.Created);
        var gestor = CorreoUnico();
        var creado = await JsonAsync(await PostAsync($"{Admin}/users", new
        {
            nombre = "Gestor", correo = gestor, rolId = rol.GetProperty("id").GetGuid(), sucursalId = await SucursalAsync(),
        }), HttpStatusCode.Created);
        await ExecCommittedAsync($"UPDATE usuario SET debe_cambiar_contrasena = false WHERE email = '{gestor}'");
        using var comoGestor = await EntrarComoAsync(gestor, creado.GetProperty("contrasenaTemporal").GetString()!);
        var idAdmin = await IdDeAsync(CorreoAdmin);

        await ExecCommittedAsync(
            "DROP TABLE IF EXISTS qa_admins_activos; " +
            "CREATE TABLE qa_admins_activos AS SELECT id FROM usuario WHERE activo AND rol_id = md5('rol:administrador')::uuid; " +
            $"UPDATE usuario SET activo = false WHERE rol_id = md5('rol:administrador')::uuid AND id <> '{idAdmin}';");
        try
        {
            await AssertConflictAsync(await comoGestor.PostAsJsonAsync($"{Admin}/users/{idAdmin}/deactivate", new { }), "ultimo_admin");
        }
        finally
        {
            await ExecCommittedAsync("UPDATE usuario SET activo = true WHERE id IN (SELECT id FROM qa_admins_activos); DROP TABLE qa_admins_activos;");
        }
    }

    private async Task<HttpClient> EntrarComoAsync(string correo, string clave)
    {
        var http = ClienteAnonimo(Factory);
        var login = await http.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = clave });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        UsarTokenCsrf(http, login);
        return http;
    }

    [Fact]
    public async Task Deactivating_closes_the_session_and_activating_restores_access()
    {
        var correo = CorreoUnico();
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: true);
        using var sesion = await ClienteConSesionAsync(Factory, correo);
        var id = await IdDeAsync(correo);

        var desactivado = await JsonAsync(await PostAsync($"{Admin}/users/{id}/deactivate", new { }), HttpStatusCode.OK);
        Assert.False(desactivado.GetProperty("activo").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await sesion.GetAsync($"{Admin}/home")).StatusCode);

        Assert.True((await JsonAsync(await PostAsync($"{Admin}/users/{id}/activate", new { }), HttpStatusCode.OK)).GetProperty("activo").GetBoolean());
        using var otraVez = await ClienteConSesionAsync(Factory, correo);
        Assert.Equal(HttpStatusCode.OK, (await otraVez.GetAsync($"{Admin}/home")).StatusCode);
    }

    [Fact]
    public async Task Reset_password_gives_a_temporary_one_and_closes_sessions()
    {
        var correo = CorreoUnico();
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: true);
        using var sesion = await ClienteConSesionAsync(Factory, correo);
        var id = await IdDeAsync(correo);

        var reset = await JsonAsync(await PostAsync($"{Admin}/users/{id}/reset-password", new { }), HttpStatusCode.OK);
        var temporal = reset.GetProperty("contrasenaTemporal").GetString()!;

        Assert.True(reset.GetProperty("usuario").GetProperty("debeCambiarContrasena").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await sesion.GetAsync($"{Admin}/home")).StatusCode);
        using var nueva = ClienteAnonimo(Factory);
        Assert.Equal(HttpStatusCode.Unauthorized, (await nueva.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await nueva.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = temporal })).StatusCode);
    }

    [Fact]
    public async Task Changing_own_password_with_wrong_current_returns_400()
    {
        using var http = await ClienteConSesionAsync(Factory, CorreoUnico());
        await AssertFieldErrorAsync(await http.PostAsJsonAsync($"{Admin}/auth/change-password", new { actual = "incorrecta-123", nueva = "Nueva-Clave-2027" }), "actual");
    }
}
