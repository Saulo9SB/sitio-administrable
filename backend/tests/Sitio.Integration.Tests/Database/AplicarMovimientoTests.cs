using static Sitio.Integration.Tests.Database.DatosPrueba;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-025: fn_aplicar_movimiento, una prueba por cada tipo y sus fallas. Usa los datos de QA-001.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class AplicarMovimientoTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private static readonly string Martillo = ProductosPieza[0];
    private static readonly string Clavo = ProductosKilo[0];
    private static readonly string Almacen = A01(Centro);

    private static string Mov(string tipo, string cantidad, string producto = "", string? motivo = null, string? almacen = null) =>
        $"SELECT fn_aplicar_movimiento({(producto == "" ? Martillo : producto)}, {almacen ?? Almacen}, '{tipo}', {cantidad}, {(motivo is null ? "NULL" : $"'{motivo}'")}, 'qa@negocio.mx');";

    private static string Existencia(string producto = "") =>
        $"SELECT stock || '/' || reservado FROM existencia WHERE producto_id = {(producto == "" ? Martillo : producto)} AND almacen_id = {Almacen}";

    [Fact]
    public Task Fixture_has_two_branches_three_warehouses_five_products_and_four_users() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Base);
        Assert.Equal("2|3|5|4", await sql.ScalarAsync<string>(
            "SELECT (SELECT count(*) FROM sucursal) || '|' || (SELECT count(*) FROM almacen) || '|' || " +
            "(SELECT count(*) FROM producto WHERE slug LIKE 'qa-%') || '|' || (SELECT count(*) FROM usuario WHERE email LIKE '%@qa.test')"));
    });

    [Fact]
    public Task Entry_creates_the_stock_row_and_logs_the_movement() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Base + Mov("entrada", "10"));
        Assert.Equal("10.000/0.000", await sql.ScalarAsync<string>(Existencia()));
        Assert.Equal("entrada|10.000|qa@negocio.mx", await sql.ScalarAsync<string>(
            "SELECT tipo || '|' || cantidad || '|' || usuario FROM movimiento_inventario"));
    });

    [Fact]
    public Task Reserve_release_and_deliver_move_reserved_and_physical() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Base + Mov("entrada", "10") + Mov("reserva", "4"));
        Assert.Equal("10.000/4.000", await sql.ScalarAsync<string>(Existencia()));
        await sql.ExecAsync(Mov("liberacion", "1"));
        Assert.Equal("10.000/3.000", await sql.ScalarAsync<string>(Existencia()));
        await sql.ExecAsync(Mov("entrega", "3"));
        Assert.Equal("7.000/0.000", await sql.ScalarAsync<string>(Existencia()));
        Assert.Equal(4L, await sql.ScalarAsync<long>("SELECT count(*) FROM movimiento_inventario"));
    });

    [Fact]
    public Task Counter_sale_comes_from_available() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Base + Mov("entrada", "5") + Mov("reserva", "2") + Mov("venta", "3"));
        Assert.Equal("2.000/2.000", await sql.ScalarAsync<string>(Existencia()));
    });

    [Fact]
    public Task Negative_adjustment_with_reason_is_applied() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Base + Mov("entrada", "5") + Mov("ajuste", "-2", motivo: "Merma"));
        Assert.Equal("3.000/0.000", await sql.ScalarAsync<string>(Existencia()));
    });

    [Fact]
    public Task Reserving_more_than_available_fails() =>
        AssertRejectedByAsync("ck_movimiento_disponible", Base + Mov("entrada", "5") + Mov("reserva", "3") + Mov("reserva", "3"));

    [Fact]
    public Task Selling_more_than_available_fails() =>
        AssertRejectedByAsync("ck_movimiento_disponible", Base + Mov("entrada", "5") + Mov("reserva", "4") + Mov("venta", "2"));

    [Fact]
    public Task Adjusting_below_reserved_fails() =>
        AssertRejectedByAsync("ck_movimiento_disponible", Base + Mov("entrada", "5") + Mov("reserva", "4") + Mov("ajuste", "-2", motivo: "Conteo"));

    [Fact]
    public Task Releasing_more_than_reserved_fails() =>
        AssertRejectedByAsync("ck_movimiento_reservado", Base + Mov("entrada", "5") + Mov("reserva", "1") + Mov("liberacion", "2"));

    [Fact]
    public Task A_failed_movement_leaves_nothing_behind() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Base + Mov("entrada", "5") + "SAVEPOINT antes;");
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => sql.ExecAsync(Mov("venta", "9")));
        await sql.ExecAsync("ROLLBACK TO SAVEPOINT antes;");
        Assert.Equal("5.000/0.000", await sql.ScalarAsync<string>(Existencia()));
        Assert.Equal(1L, await sql.ScalarAsync<long>("SELECT count(*) FROM movimiento_inventario"));
    });

    [Fact]
    public Task Pieces_do_not_accept_decimals() =>
        AssertRejectedByAsync("ck_movimiento_precision", Base + Mov("entrada", "1.5"));

    [Fact]
    public Task Kilos_accept_three_decimals() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(Base + Mov("entrada", "2.125", producto: Clavo));
        Assert.Equal("2.125/0.000", await sql.ScalarAsync<string>(Existencia(Clavo)));
    });

    [Fact]
    public Task Inactive_warehouse_is_rejected() => AssertRejectedByAsync(
        "ck_movimiento_almacen_activo",
        Base + $"UPDATE almacen SET activo = false WHERE id = {CentroA02};" + Mov("entrada", "1", almacen: CentroA02));

    [Fact]
    public Task Public_role_cannot_execute_it() => AssertRejectedAsync(
        "42501", Base + "GRANT rol_public TO CURRENT_USER; SET LOCAL ROLE rol_public;" + Mov("entrada", "1"));
}
