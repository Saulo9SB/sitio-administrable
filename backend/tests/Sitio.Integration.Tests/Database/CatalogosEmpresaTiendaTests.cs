using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Domain.Tienda;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-011 (régimen capital) y DB-026 (configuración de tienda y métodos de pago).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class CatalogosEmpresaTiendaTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private static string Regimen(string abreviatura) =>
        "INSERT INTO regimen_capital (id, abreviatura, descripcion, activo, orden, created_at, updated_at, updated_by) " +
        $"VALUES (md5(random()::text || clock_timestamp()::text)::uuid, '{abreviatura}', 'Prueba', true, 9, now(), now(), 'prueba');";

    // ---- DB-011 ----

    [Fact]
    public async Task Seed_loads_the_five_capital_regimes()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        var regimenes = await context.RegimenesCapital.AsNoTracking().OrderBy(r => r.Orden).Select(r => r.Abreviatura).ToListAsync();
        Assert.Equal(["S.A. de C.V.", "S. de R.L. de C.V.", "S.A.P.I. de C.V.", "S.C.", "A.C."], regimenes);
    }

    [Theory]
    [InlineData("S.A. de C.V.")]
    [InlineData("s.a. DE c.v.")]
    public Task Duplicate_abbreviation_is_rejected(string abreviatura) =>
        AssertRejectedByAsync("ux_regimen_capital_abreviatura", Regimen(abreviatura));

    [Fact]
    public Task New_abbreviation_is_accepted() => AssertAcceptedAsync(Regimen("S.A.S."));

    [Fact]
    public Task Blank_abbreviation_is_rejected() => AssertRejectedByAsync("ck_regimen_capital_abreviatura", Regimen(" "));

    // ---- DB-026 ----

    [Fact]
    public async Task Seed_has_open_store_and_default_expirations()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        var tienda = await context.StoreSettings.AsNoTracking().SingleAsync();
        var metodos = await context.MetodosPago.AsNoTracking().OrderBy(m => m.Orden).ToListAsync();

        Assert.True(tienda.TiendaAbierta);
        Assert.Null(tienda.SpeiClabe);
        Assert.Equal(
            [(ClaveMetodoPago.Tarjeta, 30), (ClaveMetodoPago.EfectivoMostrador, 1440), (ClaveMetodoPago.EfectivoDomicilio, (int?)null), (ClaveMetodoPago.Spei, 1440)],
            metodos.Select(m => (m.Clave, m.VencimientoMinutos)));
        Assert.Equal([ClaveMetodoPago.EfectivoMostrador], metodos.Where(m => m.Activo).Select(m => m.Clave));
    }

    [Fact]
    public Task Payment_keys_are_snake_case() => InRollbackAsync(async sql =>
        Assert.Equal("efectivo_domicilio,efectivo_mostrador,spei,tarjeta",
            await sql.ScalarAsync<string>("SELECT string_agg(clave, ',' ORDER BY clave) FROM metodo_pago")));

    [Theory]
    [InlineData("01218000123456789")]    // 17 dígitos
    [InlineData("0121800012345678901")]  // 19 dígitos
    [InlineData("01218000123456789A")]   // letra
    public Task Clabe_with_wrong_length_or_letters_is_rejected(string clabe) => AssertRejectedAsync(
        clabe.Length > 18 ? "22001" : "23514",
        $"UPDATE store_settings SET spei_banco = 'BBVA', spei_titular = 'Mi negocio', spei_clabe = '{clabe}';");

    [Fact]
    public Task Complete_spei_data_is_accepted() => AssertAcceptedAsync(
        "UPDATE store_settings SET spei_banco = 'BBVA', spei_titular = 'Mi negocio', spei_clabe = '012180001234567891';");

    [Fact]
    public Task Incomplete_spei_data_is_rejected() => AssertRejectedByAsync(
        "ck_store_settings_spei_completo", "UPDATE store_settings SET spei_clabe = '012180001234567891';");

    [Fact]
    public Task Closing_without_message_is_rejected() => AssertRejectedByAsync(
        "ck_store_settings_cerrada_con_mensaje", "UPDATE store_settings SET tienda_abierta = false;");

    [Fact]
    public Task Closing_with_message_is_accepted() => AssertAcceptedAsync(
        "UPDATE store_settings SET tienda_abierta = false, mensaje_cerrada = 'Cerrado por inventario hasta el lunes';");

    [Fact]
    public Task Second_settings_row_is_rejected() => AssertRejectedByAsync(
        "ck_store_settings_singleton",
        "INSERT INTO store_settings (id, tienda_abierta, umbral_pocas_existencias, limite_pedidos_por_ip, created_at, updated_at, updated_by) VALUES (2, true, 5, 20, now(), now(), 'prueba');");

    [Fact]
    public Task Settings_row_cannot_be_deleted() => AssertRejectedAsync("23001", "DELETE FROM store_settings;");

    [Fact]
    public Task Home_delivery_cash_never_expires() => AssertRejectedByAsync(
        "ck_metodo_pago_vencimiento", "UPDATE metodo_pago SET vencimiento_minutos = 60 WHERE clave = 'efectivo_domicilio';");

    [Theory]
    [InlineData("NULL")]
    [InlineData("4")]
    [InlineData("10081")]
    public Task Other_methods_need_an_expiration_in_range(string minutos) => AssertRejectedByAsync(
        "ck_metodo_pago_vencimiento", $"UPDATE metodo_pago SET vencimiento_minutos = {minutos} WHERE clave = 'spei';");

    [Fact]
    public Task Unknown_payment_method_is_rejected() => AssertRejectedByAsync(
        "ck_metodo_pago_clave",
        "INSERT INTO metodo_pago (clave, nombre, activo, vencimiento_minutos, orden, created_at, updated_at, updated_by) VALUES ('bitcoin', 'Bitcoin', false, 30, 9, now(), now(), 'prueba');");
}
