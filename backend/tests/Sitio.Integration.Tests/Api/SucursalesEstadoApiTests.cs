using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-013: desactivar/activar sucursal con verificación de dependencias.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class SucursalesEstadoApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Admin = "/api/admin";

    private async Task<(Guid Empresa, Guid Sucursal)> SucursalAsync(string abreviatura)
    {
        var capital = (await JsonAsync(await Client.GetAsync($"{Admin}/catalogos/regimen-capital"), HttpStatusCode.OK)).EnumerateArray().First().GetProperty("id").GetGuid();
        var letras = new string([.. Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26)))]);
        var empresa = await JsonAsync(await PostAsync($"{Admin}/empresas", new
        {
            abreviatura = "S" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), razonSocial = "EMPRESA SUCURSAL", tipoPersona = "moral",
            rfc = letras + FechaHomoclaveRfc(), regimenFiscal = "601", regimenCapitalId = capital, usoCfdi = "G03", codigoPostalFiscal = "37000",
        }), HttpStatusCode.Created);
        var id = empresa.GetProperty("id").GetGuid();
        var sucursal = await JsonAsync(await PostAsync($"{Admin}/empresas/{id}/sucursales", new { abreviatura, nombre = abreviatura + " " + Guid.NewGuid().ToString("N")[..4] }), HttpStatusCode.Created);
        return (id, sucursal.GetProperty("id").GetGuid());
    }

    private async Task InsertarPedidoPendienteAsync(Guid sucursalId, string clave)
    {
        await ExecCommittedAsync(
            "INSERT INTO pedido (id, sucursal_id, cliente_nombre, cliente_telefono, tipo_entrega, metodo_pago, estado_pago, requiere_factura, " +
            $"subtotal, envio, total, created_at, updated_at, updated_by) " +
            $"VALUES (md5('pedido:{clave}')::uuid, '{sucursalId}', 'Cliente {clave}', '4771234567', 'recoger', 'efectivo_mostrador', 'pendiente', false, " +
            $"100, 0, 100, now(), now(), 'qa');");
    }

    private async Task InsertarPedidoEntregadoAsync(Guid sucursalId, string clave)
    {
        await ExecCommittedAsync(
            "INSERT INTO pedido (id, sucursal_id, cliente_nombre, cliente_telefono, tipo_entrega, metodo_pago, estado_pago, estado_entrega, requiere_factura, " +
            $"subtotal, envio, total, paid_at, created_at, updated_at, updated_by) " +
            $"VALUES (md5('pedido:{clave}')::uuid, '{sucursalId}', 'Cliente {clave}', '4771234567', 'recoger', 'efectivo_mostrador', 'pagado', 'entregado', false, " +
            $"100, 0, 100, now(), now(), now(), 'qa');");
    }

    [Fact]
    public async Task Desactivar_sin_confirmar_devuelve_dependencias_y_sucursal_sigue_activa()
    {
        var (_, sucursal) = await SucursalAsync("SINCONF");
        await InsertarPedidoPendienteAsync(sucursal, "PEND1");
        await InsertarPedidoEntregadoAsync(sucursal, "ENT1");

        var resp = await JsonAsync(await PostAsync($"{Admin}/sucursales/{sucursal}/desactivar", new { confirmar = false, motivo = "" }), HttpStatusCode.OK);

        Assert.True(resp.GetProperty("almacenes").GetArrayLength() >= 1);
        var almacen = resp.GetProperty("almacenes").EnumerateArray().First(a => a.GetProperty("codigo").GetString() == "A01");
        Assert.Equal("A01", almacen.GetProperty("codigo").GetString());

        Assert.True(resp.GetProperty("pedidosPendientes").GetArrayLength() >= 1);
        Assert.Equal(JsonValueKind.Array, resp.GetProperty("usuarios").ValueKind);

        await InRollbackAsync(async sql =>
        {
            var activa = await sql.ScalarAsync<bool>($"SELECT activa FROM sucursal WHERE id = '{sucursal}'");
            Assert.True(activa);
        });
    }

    [Fact]
    public async Task Desactivar_confirmar_sin_motivo_devuelve_400_con_error_en_motivo()
    {
        var (_, sucursal) = await SucursalAsync("SINMOTIVO");

        var resp = await PostAsync($"{Admin}/sucursales/{sucursal}/desactivar", new { confirmar = true, motivo = "" });

        await AssertFieldErrorAsync(resp, "motivo");
    }

    [Fact]
    public async Task Desactivar_con_pedido_pendiente_y_confirmar_devuelve_409_y_sucursal_sigue_activa()
    {
        var (_, sucursal) = await SucursalAsync("CONPEND");
        await InsertarPedidoPendienteAsync(sucursal, "PEND2");

        var resp = await PostAsync($"{Admin}/sucursales/{sucursal}/desactivar", new { confirmar = true, motivo = "Cierre temporal" });

        await AssertConflictAsync(resp, "sucursal_con_pedidos_pendientes");
        var json = await JsonAsync(resp, HttpStatusCode.Conflict);
        Assert.True(json.GetProperty("pedidos").GetArrayLength() >= 1);

        await InRollbackAsync(async sql =>
        {
            var activa = await sql.ScalarAsync<bool>($"SELECT activa FROM sucursal WHERE id = '{sucursal}'");
            Assert.True(activa);
        });
    }

    [Fact]
    public async Task Desactivar_sin_pedidos_pendientes_confirmar_con_motivo_desactiva_sucursal_y_almacenes_y_oculta_de_vista_publica()
    {
        var (_, sucursal) = await SucursalAsync("SINPEND");
        await InsertarPedidoEntregadoAsync(sucursal, "ENT2");

        var resp = await JsonAsync(await PostAsync($"{Admin}/sucursales/{sucursal}/desactivar", new { confirmar = true, motivo = "Cierre definitivo" }), HttpStatusCode.OK);

        Assert.Equal(sucursal, resp.GetProperty("id").GetGuid());
        Assert.False(resp.GetProperty("activa").GetBoolean());
        Assert.True(resp.GetProperty("almacenesDesactivados").GetInt32() >= 1);

        await InRollbackAsync(async sql =>
        {
            var activa = await sql.ScalarAsync<bool>($"SELECT activa FROM sucursal WHERE id = '{sucursal}'");
            Assert.False(activa);

            var almacenesActivos = await sql.ScalarAsync<long>($"SELECT count(*) FROM almacen WHERE sucursal_id = '{sucursal}' AND activo");
            Assert.Equal(0L, almacenesActivos);

            var enVistaPublica = await sql.ScalarAsync<long>($"SELECT count(*) FROM v_public_sucursal WHERE id = '{sucursal}'");
            Assert.Equal(0L, enVistaPublica);
        });
    }

    [Fact]
    public async Task Activar_reactiva_sucursal_y_almacen_principal()
    {
        var (_, sucursal) = await SucursalAsync("REACTIVAR");
        await InsertarPedidoEntregadoAsync(sucursal, "ENT3");

        await JsonAsync(await PostAsync($"{Admin}/sucursales/{sucursal}/desactivar", new { confirmar = true, motivo = "Cierre temporal" }), HttpStatusCode.OK);

        var resp = await JsonAsync(await PostAsync($"{Admin}/sucursales/{sucursal}/activar", new { }), HttpStatusCode.OK);

        Assert.Equal(sucursal, resp.GetProperty("id").GetGuid());
        Assert.True(resp.GetProperty("activa").GetBoolean());

        await InRollbackAsync(async sql =>
        {
            var activa = await sql.ScalarAsync<bool>($"SELECT activa FROM sucursal WHERE id = '{sucursal}'");
            Assert.True(activa);

            var principalActivo = await sql.ScalarAsync<bool>($"SELECT activo FROM almacen WHERE sucursal_id = '{sucursal}' AND es_principal");
            Assert.True(principalActivo);
        });
    }

    [Fact]
    public async Task Desactivar_id_inexistente_devuelve_404()
    {
        var inexistente = Guid.NewGuid();

        var resp = await PostAsync($"{Admin}/sucursales/{inexistente}/desactivar", new { confirmar = false });

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task Activar_id_inexistente_devuelve_404()
    {
        var inexistente = Guid.NewGuid();

        var resp = await PostAsync($"{Admin}/sucursales/{inexistente}/activar", new { });

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }
}