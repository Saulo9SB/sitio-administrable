using System.Globalization;
using System.Net;
using Sitio.Integration.Tests.Database;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-064: contactos pendientes (creados desde la web): aprobar o rechazar.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlApiCollection.Name)]
public class ContactosPendientesApiTests(PostgreSqlFixture db) : AdminApiDbTestBase(db)
{
    private const string Admin = "/api/admin";

    private static string Telefono() => "33" + Random.Shared.Next(10_000_000, 99_999_999).ToString(CultureInfo.InvariantCulture);

    private async Task<Guid> CrearClienteAsync(string telefono) =>
        (await JsonAsync(await PostAsync($"{Admin}/customers", new { telefono, nombre = "Cliente pendientes", esGenerico = true }), HttpStatusCode.Created))
            .GetProperty("id").GetGuid();

    /// <summary>Como lo dejaría el sitio público: pendiente, activo y no principal.</summary>
    private async Task<Guid> ContactoPendienteAsync(string? telefono = null)
    {
        var clienteId = await CrearClienteAsync(Telefono());
        var id = Guid.CreateVersion7();
        await ExecCommittedAsync(
            "INSERT INTO cliente_contacto (id, cliente_id, nombre, telefono, correo, recibe_facturas, es_principal, estado, activo, created_at, updated_at, updated_by) " +
            $"VALUES ('{id}', '{clienteId}', 'Contacto de la web', '{telefono ?? Telefono()}', 'web{id:N}@sitio.test', true, false, 'pendiente', true, now(), now(), 'publico')");
        return id;
    }

    private async Task<bool> EstaPendienteAsync(Guid id) =>
        (await JsonAsync(await Client.GetAsync($"{Admin}/contacts/pending"), HttpStatusCode.OK))
            .EnumerateArray().Any(x => x.GetProperty("id").GetGuid() == id);

    [Fact]
    public async Task Pending_contact_is_listed_with_its_customer()
    {
        var id = await ContactoPendienteAsync();

        var item = (await JsonAsync(await Client.GetAsync($"{Admin}/contacts/pending"), HttpStatusCode.OK))
            .EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == id);

        Assert.Equal("pendiente", item.GetProperty("estado").GetString());
        Assert.Equal("Cliente pendientes", item.GetProperty("clienteNombre").GetString());
    }

    [Fact]
    public async Task Approving_leaves_the_contact_usable_and_out_of_pending()
    {
        var id = await ContactoPendienteAsync();

        var json = await JsonAsync(await PostAsync($"{Admin}/contacts/{id}/approve", new { }), HttpStatusCode.OK);

        Assert.Equal("aprobado", json.GetProperty("estado").GetString());
        Assert.False(await EstaPendienteAsync(id));
        await InRollbackAsync(async sql => Assert.True(await sql.ScalarAsync<bool>(
            $"SELECT activo AND estado = 'aprobado' FROM cliente_contacto WHERE id = '{id}'")));
    }

    [Fact]
    public async Task Rejecting_keeps_the_record_and_frees_the_phone()
    {
        var telefono = Telefono();
        var id = await ContactoPendienteAsync(telefono);

        var json = await JsonAsync(await PostAsync($"{Admin}/contacts/{id}/reject", new { }), HttpStatusCode.OK);

        Assert.Equal("rechazado", json.GetProperty("estado").GetString());
        await InRollbackAsync(async sql => Assert.False(await sql.ScalarAsync<bool>(
            $"SELECT activo FROM cliente_contacto WHERE id = '{id}' AND estado = 'rechazado'")));
        // Su teléfono ya lo puede usar otro cliente.
        await CrearClienteAsync(telefono);
    }

    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task Resolving_twice_returns_409_contacto_resuelto(string accion)
    {
        var id = await ContactoPendienteAsync();
        await JsonAsync(await PostAsync($"{Admin}/contacts/{id}/{accion}", new { }), HttpStatusCode.OK);

        await AssertConflictAsync(await PostAsync($"{Admin}/contacts/{id}/approve", new { }), "contacto_resuelto");
    }

    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task Unknown_contact_returns_404(string accion) =>
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync($"{Admin}/contacts/{Guid.NewGuid()}/{accion}", new { })).StatusCode);
}
