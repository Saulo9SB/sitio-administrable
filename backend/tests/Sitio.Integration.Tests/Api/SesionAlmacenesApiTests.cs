using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Sitio.AdminApi.Modules;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>SEC-001 (cookie segura y 401), SEC-002 (login, bloqueo y límite por IP) y API-014 (almacenes).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class SesionAlmacenesApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private static string LetrasAleatorias(int n) => new([.. Enumerable.Range(0, n).Select(_ => (char)('A' + Random.Shared.Next(26)))]);

    private const string Admin = "/api/admin";

    private static string CorreoUnico() => $"u{Guid.NewGuid():N}"[..12] + "@sitio.test";

    // ---- SEC-001 ----

    [Fact]
    public async Task Endpoints_without_session_return_401_not_a_redirect()
    {
        using var anonimo = ClienteAnonimo(Factory);
        var respuesta = await anonimo.GetAsync($"{Admin}/home");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Null(respuesta.Headers.Location);
    }

    [Fact]
    public void Session_cookie_is_httponly_secure_strict_and_sliding_30_minutes()
    {
        var cookie = Factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityConstants.ApplicationScheme);
        Assert.True(cookie.Cookie.HttpOnly);
        Assert.Equal(CookieSecurePolicy.Always, cookie.Cookie.SecurePolicy);
        Assert.Equal(SameSiteMode.Strict, cookie.Cookie.SameSite);
        Assert.True(cookie.SlidingExpiration);
        Assert.Equal(TimeSpan.FromMinutes(30), cookie.ExpireTimeSpan);
    }

    [Fact]
    public async Task Login_sets_the_cookie_and_me_returns_permissions()
    {
        using var http = await ClienteConSesionAsync(Factory);
        var me = await JsonAsync(await http.GetAsync($"{Admin}/auth/me"), HttpStatusCode.OK);

        Assert.Equal(CorreoAdmin, me.GetProperty("correo").GetString());
        Assert.True(me.GetProperty("esAdministrador").GetBoolean());
        Assert.Contains("usuarios.editar", me.GetProperty("permisos").EnumerateArray().Select(p => p.GetString()));
    }

    [Fact]
    public async Task Logout_closes_the_session()
    {
        using var http = await ClienteConSesionAsync(Factory);
        Assert.Equal(HttpStatusCode.NoContent, (await http.PostAsync($"{Admin}/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync($"{Admin}/auth/me")).StatusCode);
    }

    // ---- SEC-002 ----

    [Fact]
    public async Task Unknown_email_and_wrong_password_get_the_same_message()
    {
        await AsegurarUsuarioAsync(Factory, "real@sitio.test", ClaveAdmin, esAdministrador: true);
        using var anonimo = ClienteAnonimo(Factory);

        var noExiste = await JsonAsync(await anonimo.PostAsJsonAsync($"{Admin}/auth/login", new { correo = "nadie@sitio.test", contrasena = "x" }), HttpStatusCode.Unauthorized);
        var malaClave = await JsonAsync(await anonimo.PostAsJsonAsync($"{Admin}/auth/login", new { correo = "real@sitio.test", contrasena = "incorrecta" }), HttpStatusCode.Unauthorized);

        Assert.Equal(AuthEndpoints.MensajeFallo, noExiste.GetProperty("detail").GetString());
        Assert.Equal(noExiste.GetProperty("detail").GetString(), malaClave.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Five_failures_lock_the_account_even_with_the_right_password()
    {
        var correo = CorreoUnico();
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: true);
        using var anonimo = ClienteAnonimo(Factory);
        for (var i = 0; i < 5; i++)
        {
            await anonimo.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = "incorrecta" });
        }

        var conClaveBuena = await anonimo.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin });
        Assert.Equal(HttpStatusCode.Unauthorized, conClaveBuena.StatusCode);
    }

    [Fact]
    public async Task Inactive_user_gets_a_generic_401()
    {
        var correo = CorreoUnico();
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: true, activo: false);
        using var anonimo = ClienteAnonimo(Factory);
        var json = await JsonAsync(await anonimo.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin }), HttpStatusCode.Unauthorized);
        Assert.Equal(AuthEndpoints.MensajeFallo, json.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task More_than_the_limit_per_minute_from_one_ip_returns_429()
    {
        using var api = AdminApiFactory.With(Db.ConnectionString, loginPorMinuto: 3);
        using var anonimo = ClienteAnonimo(api);
        var codigos = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
        {
            codigos.Add((await anonimo.PostAsJsonAsync($"{Admin}/auth/login", new { correo = "nadie@sitio.test", contrasena = "x" })).StatusCode);
        }

        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, (HttpStatusCode)429], codigos);
    }

    [Fact]
    public async Task Changes_are_audited_with_the_user_email() => await InRollbackAsync(async sql =>
    {
        var marca = await JsonAsync(await PostAsync($"{Admin}/marcas", new { nombre = Unico("Firmada") }), HttpStatusCode.Created);
        Assert.Equal(CorreoAdmin, await sql.ScalarAsync<string>(
            $"SELECT usuario FROM audit_log WHERE entidad = 'marca' AND entidad_id = '{marca.GetProperty("id").GetGuid()}'"));
    });

    // ---- API-014 ----

    private async Task<Guid> SucursalAsync()
    {
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var rfc = LetrasAleatorias(3) + FechaHomoclaveRfc();
        var empresa = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = "A" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), razonSocial = "EMPRESA ALMACENES", tipoPersona = "moral",
            rfc, regimenFiscal = "601", regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        var sucursal = await JsonAsync(await PostAsync($"{Admin}/empresas/{empresa.GetProperty("id").GetGuid()}/sucursales", new { abreviatura = "CENTRO", nombre = "Centro" }), HttpStatusCode.Created);
        return sucursal.GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Additional_warehouse_is_created_renamed_and_deactivated()
    {
        var sucursal = await SucursalAsync();
        var a02 = await JsonAsync(await PostAsync($"{Admin}/sucursales/{sucursal}/almacenes", new { codigo = "a02", nombre = "Bodega" }), HttpStatusCode.Created);
        var id = a02.GetProperty("id").GetGuid();

        Assert.Equal("A02", a02.GetProperty("codigo").GetString());
        Assert.Equal("Bodega norte", (await JsonAsync(await PutAsync($"{Admin}/almacenes/{id}", new { nombre = "Bodega norte" }), HttpStatusCode.OK)).GetProperty("nombre").GetString());
        Assert.False((await JsonAsync(await PostAsync($"{Admin}/almacenes/{id}/desactivar", new { }), HttpStatusCode.OK)).GetProperty("activo").GetBoolean());
    }

    [Fact]
    public async Task A01_code_is_reserved_and_duplicates_return_409()
    {
        var sucursal = await SucursalAsync();
        await AssertFieldErrorAsync(await PostAsync($"{Admin}/sucursales/{sucursal}/almacenes", new { codigo = "A01", nombre = "Otro" }), "codigo");
        await JsonAsync(await PostAsync($"{Admin}/sucursales/{sucursal}/almacenes", new { codigo = "A03", nombre = "Uno" }), HttpStatusCode.Created);
        await AssertConflictAsync(await PostAsync($"{Admin}/sucursales/{sucursal}/almacenes", new { codigo = "A03", nombre = "Dos" }), "almacen_duplicado");
    }

    [Fact]
    public async Task Main_warehouse_cannot_be_deactivated()
    {
        var sucursal = await SucursalAsync();
        var a01 = (await JsonAsync(await Client.GetAsync($"{Admin}/sucursales/{sucursal}/almacenes"), HttpStatusCode.OK)).EnumerateArray().Single();
        await AssertConflictAsync(await PostAsync($"{Admin}/almacenes/{a01.GetProperty("id").GetGuid()}/desactivar", new { }), "almacen_principal");
    }

    [Fact]
    public async Task Warehouse_with_stock_cannot_be_deactivated()
    {
        var sucursal = await SucursalAsync();
        var a02 = await JsonAsync(await PostAsync($"{Admin}/sucursales/{sucursal}/almacenes", new { codigo = "A02", nombre = "Con stock" }), HttpStatusCode.Created);
        var id = a02.GetProperty("id").GetGuid();
        var slug = $"p-{Guid.NewGuid():N}";
        await ExecCommittedAsync(
            "INSERT INTO producto (id,nombre,slug,estado,vender_en_linea,created_at,updated_at,updated_by) " +
            $"VALUES (md5('{slug}')::uuid,'Prod {slug}','{slug}','borrador',false,now(),now(),'prueba');" +
            "INSERT INTO existencia (producto_id, almacen_id, stock, reservado, minimo, created_at, updated_at, updated_by) " +
            $"VALUES (md5('{slug}')::uuid, '{id}', 4, 0, 0, now(), now(), 'prueba');");

        await AssertConflictAsync(await PostAsync($"{Admin}/almacenes/{id}/desactivar", new { }), "almacen_con_existencias");
    }
}
