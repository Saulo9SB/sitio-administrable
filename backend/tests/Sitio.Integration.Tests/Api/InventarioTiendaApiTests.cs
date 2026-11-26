using System.Net;
using System.Net.Http.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-041 (existencias por sucursal) y vistas públicas de la tienda (PUB-013).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class InventarioTiendaApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Admin = "/api/admin";

    private async Task<(Guid Empresa, Guid Sucursal)> SucursalAsync(string abreviatura)
    {
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var letras = new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]);
        var empresa = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = "I" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), razonSocial = "EMPRESA INVENTARIO", tipoPersona = "moral",
            rfc = letras + FechaHomoclaveRfc(), regimenFiscal = "601", regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        var id = empresa.GetProperty("id").GetGuid();
        var sucursal = await JsonAsync(await PostAsync($"{Admin}/empresas/{id}/sucursales", new { abreviatura, nombre = abreviatura + " " + Guid.NewGuid().ToString("N")[..4] }), HttpStatusCode.Created);
        return (id, sucursal.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Inventory_shows_only_the_users_branch()
    {
        var (_, centro) = await SucursalAsync("CENTRO");
        var (_, norte) = await SucursalAsync("NORTE");
        var slug = $"inv-{Guid.NewGuid():N}";
        await ExecCommittedAsync(
            "INSERT INTO producto (id,nombre,slug,estado,unidad_medida_id,vender_en_linea,created_at,updated_at,updated_by) " +
            $"VALUES (md5('{slug}')::uuid,'Prod {slug}','{slug}','borrador',(SELECT id FROM unidad_medida WHERE clave='PZA'),false,now(),now(),'qa');" +
            $"SELECT fn_aplicar_movimiento(md5('{slug}')::uuid, (SELECT id FROM almacen WHERE sucursal_id = '{centro}' AND codigo='A01'), 'entrada', 4, NULL, 'qa');" +
            $"SELECT fn_aplicar_movimiento(md5('{slug}')::uuid, (SELECT id FROM almacen WHERE sucursal_id = '{norte}' AND codigo='A01'), 'entrada', 9, NULL, 'qa');");

        // Administrador: ve las dos.
        var todas = await JsonAsync(await Client.GetAsync($"{Admin}/inventory?producto={await IdProductoAsync(slug)}"), HttpStatusCode.OK);
        Assert.Equal(2, todas.GetArrayLength());

        // Almacenista de CENTRO: solo la suya.
        var correo = $"alm{Guid.NewGuid():N}"[..12] + "@sitio.test";
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: false, sucursalId: centro);
        await ExecCommittedAsync($"UPDATE usuario SET rol_id = md5('rol:almacenista')::uuid WHERE email = '{correo}'");
        using var almacenista = ClienteAnonimo(Factory);
        UsarTokenCsrf(almacenista, await almacenista.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin }));

        var suyas = await JsonAsync(await almacenista.GetAsync($"{Admin}/inventory?producto={await IdProductoAsync(slug)}"), HttpStatusCode.OK);
        var fila = Assert.Single(suyas.EnumerateArray());
        Assert.Equal(centro, fila.GetProperty("sucursalId").GetGuid());
        Assert.Equal(4m, fila.GetProperty("disponible").GetDecimal());
    }

    private async Task<Guid> IdProductoAsync(string slug)
    {
        Guid id = default;
        await InRollbackAsync(async sql => id = await sql.ScalarAsync<Guid>($"SELECT id FROM producto WHERE slug = '{slug}'"));
        return id;
    }

    [Fact]
    public async Task Seller_without_inventory_permission_gets_403() // el Vendedor no tiene inventario.ver
    {
        var (_, centro) = await SucursalAsync("SUR");
        var correo = $"ven{Guid.NewGuid():N}"[..12] + "@sitio.test";
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: false, sucursalId: centro);
        using var vendedor = ClienteAnonimo(Factory);
        UsarTokenCsrf(vendedor, await vendedor.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin }));
        Assert.Equal(HttpStatusCode.Forbidden, (await vendedor.GetAsync($"{Admin}/inventory")).StatusCode);
    }

    private async Task<(string Slug, Guid Producto, Guid Almacen, Guid Sucursal)> ProductoConAlmacenAsync(string abreviatura, string unidad = "PZA")
    {
        var (_, sucursal) = await SucursalAsync(abreviatura);
        var slug = $"ent-{Guid.NewGuid():N}";
        await ExecCommittedAsync(
            "INSERT INTO producto (id,nombre,slug,estado,unidad_medida_id,vender_en_linea,created_at,updated_at,updated_by) " +
            $"VALUES (md5('{slug}')::uuid,'Prod {slug}','{slug}','borrador',(SELECT id FROM unidad_medida WHERE clave='{unidad}'),false,now(),now(),'qa');");
        Guid almacen = default;
        await InRollbackAsync(async sql => almacen = await sql.ScalarAsync<Guid>($"SELECT id FROM almacen WHERE sucursal_id = '{sucursal}' AND codigo = 'A01'"));
        return (slug, await IdProductoAsync(slug), almacen, sucursal);
    }

    [Fact]
    public async Task Entry_adds_stock_and_records_the_movement()
    {
        var (slug, producto, almacen, _) = await ProductoConAlmacenAsync("ENTRADA");
        var r = await JsonAsync(await PostAsync($"{Admin}/inventory/entries", new { productoId = producto, almacenId = almacen, cantidad = 6, referencia = "Factura 12" }), HttpStatusCode.OK);
        Assert.Equal(6m, r.GetProperty("stock").GetDecimal());
        await PostAsync($"{Admin}/inventory/entries", new { productoId = producto, almacenId = almacen, cantidad = 4 });
        long movimientos = 0;
        await InRollbackAsync(async sql => movimientos = await sql.ScalarAsync<long>(
            $"SELECT count(*) FROM movimiento_inventario WHERE producto_id = md5('{slug}')::uuid AND tipo = 'entrada'"));
        Assert.Equal(2L, movimientos);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task Entry_with_non_positive_quantity_is_400(int cantidad)
    {
        var (_, producto, almacen, _) = await ProductoConAlmacenAsync("CERO");
        var r = await PostAsync($"{Admin}/inventory/entries", new { productoId = producto, almacenId = almacen, cantidad });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Entry_with_too_many_decimals_is_400()
    {
        var (_, producto, almacen, _) = await ProductoConAlmacenAsync("DECIM");
        var r = await PostAsync($"{Admin}/inventory/entries", new { productoId = producto, almacenId = almacen, cantidad = 1.5m });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Stocker_cannot_enter_into_another_branch()
    {
        var (_, producto, ajeno, _) = await ProductoConAlmacenAsync("AJENA");
        var (_, propia) = await SucursalAsync("PROPIA");
        var correo = $"alm{Guid.NewGuid():N}"[..12] + "@sitio.test";
        await AsegurarUsuarioAsync(Factory, correo, ClaveAdmin, esAdministrador: false, sucursalId: propia);
        await ExecCommittedAsync($"UPDATE usuario SET rol_id = md5('rol:almacenista')::uuid WHERE email = '{correo}'");
        using var almacenista = ClienteAnonimo(Factory);
        UsarTokenCsrf(almacenista, await almacenista.PostAsJsonAsync($"{Admin}/auth/login", new { correo, contrasena = ClaveAdmin }));

        var r = await almacenista.PostAsJsonAsync($"{Admin}/inventory/entries", new { productoId = producto, almacenId = ajeno, cantidad = 1 });
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task Minimum_drives_the_alerts()
    {
        var (_, producto, almacen, _) = await ProductoConAlmacenAsync("MINIMO");
        await PostAsync($"{Admin}/inventory/entries", new { productoId = producto, almacenId = almacen, cantidad = 3 });

        var r = await Client.PutAsJsonAsync($"{Admin}/inventory/{producto}/{almacen}/minimum", new { minimo = 5 });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var alertas = await JsonAsync(await Client.GetAsync($"{Admin}/inventory/alerts"), HttpStatusCode.OK);
        Assert.Contains(alertas.EnumerateArray(), a => a.GetProperty("productoId").GetGuid() == producto);

        await Client.PutAsJsonAsync($"{Admin}/inventory/{producto}/{almacen}/minimum", new { minimo = 2 });
        alertas = await JsonAsync(await Client.GetAsync($"{Admin}/inventory/alerts"), HttpStatusCode.OK);
        Assert.DoesNotContain(alertas.EnumerateArray(), a => a.GetProperty("productoId").GetGuid() == producto);

        var negativo = await Client.PutAsJsonAsync($"{Admin}/inventory/{producto}/{almacen}/minimum", new { minimo = -1 });
        Assert.Equal(HttpStatusCode.BadRequest, negativo.StatusCode);
    }

    [Fact]
    public async Task Adjustment_needs_a_reason_and_cannot_go_below_reserved()
    {
        var (slug, producto, almacen, _) = await ProductoConAlmacenAsync("AJUSTE");
        await PostAsync($"{Admin}/inventory/entries", new { productoId = producto, almacenId = almacen, cantidad = 10 });
        await ExecCommittedAsync($"SELECT fn_aplicar_movimiento(md5('{slug}')::uuid, '{almacen}', 'reserva', 4, NULL, 'qa')");

        Assert.Equal(HttpStatusCode.BadRequest,
            (await PostAsync($"{Admin}/inventory/adjustments", new { productoId = producto, almacenId = almacen, cantidad = -1, motivo = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await PostAsync($"{Admin}/inventory/adjustments", new { productoId = producto, almacenId = almacen, cantidad = 0, motivo = "Conteo" })).StatusCode);

        var ok = await JsonAsync(await PostAsync($"{Admin}/inventory/adjustments",
            new { productoId = producto, almacenId = almacen, cantidad = -6, motivo = "Conteo físico" }), HttpStatusCode.OK);
        Assert.Equal(4m, ok.GetProperty("stock").GetDecimal());

        var conflicto = await PostAsync($"{Admin}/inventory/adjustments", new { productoId = producto, almacenId = almacen, cantidad = -1, motivo = "Merma" });
        Assert.Equal(HttpStatusCode.Conflict, conflicto.StatusCode);
        Assert.Contains("ajuste_invalido", await conflicto.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Movements_are_listed_newest_first_with_filters()
    {
        var (_, producto, almacen, sucursal) = await ProductoConAlmacenAsync("HISTORIA");
        await PostAsync($"{Admin}/inventory/entries", new { productoId = producto, almacenId = almacen, cantidad = 5, referencia = "Factura 7" });
        await PostAsync($"{Admin}/inventory/adjustments", new { productoId = producto, almacenId = almacen, cantidad = -2, motivo = "Rotura" });

        var todos = await JsonAsync(await Client.GetAsync($"{Admin}/inventory/movements?producto={producto}"), HttpStatusCode.OK);
        Assert.Equal(2, todos.GetProperty("total").GetInt32());
        var primero = todos.GetProperty("items")[0];
        Assert.Equal("ajuste", primero.GetProperty("tipo").GetString());
        Assert.Equal("Rotura", primero.GetProperty("motivo").GetString());
        Assert.Equal(sucursal, primero.GetProperty("sucursalId").GetGuid());
        Assert.Equal("A01", primero.GetProperty("almacenCodigo").GetString());
        Assert.False(string.IsNullOrEmpty(primero.GetProperty("usuario").GetString()));

        var entradas = await JsonAsync(await Client.GetAsync($"{Admin}/inventory/movements?producto={producto}&tipo=entrada"), HttpStatusCode.OK);
        Assert.Equal(1, entradas.GetProperty("total").GetInt32());

        var hoy = DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var rango = await JsonAsync(await Client.GetAsync($"{Admin}/inventory/movements?producto={producto}&desde={hoy}&hasta={hoy}"), HttpStatusCode.OK);
        Assert.Equal(2, rango.GetProperty("total").GetInt32());

        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync($"{Admin}/inventory/movements?desde=2026-12-31&hasta=2026-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync($"{Admin}/inventory/movements?tipo=robo")).StatusCode);
    }

    [Fact]
    public async Task Public_store_views_list_active_branches_and_payment_methods() => await InRollbackAsync(async sql =>
    {
        var (empresa, sucursal) = await SucursalAsync("PUBLICA");
        await sql.ExecAsync("GRANT rol_public TO CURRENT_USER; SET LOCAL ROLE rol_public;");
        Assert.Equal(1L, await sql.ScalarAsync<long>($"SELECT count(*) FROM v_public_sucursal WHERE id = '{sucursal}'"));
        Assert.True(await sql.ScalarAsync<long>("SELECT count(*) FROM v_public_metodo_pago") >= 1);
        Assert.Equal(0L, await sql.ScalarAsync<long>("SELECT count(*) FROM v_public_metodo_pago WHERE clave NOT IN (SELECT clave FROM v_public_metodo_pago)"));
        Assert.NotEqual(Guid.Empty, empresa);
    });
}
