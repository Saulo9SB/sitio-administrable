using static Sitio.Integration.Tests.Database.DatosPrueba;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-035 a DB-044: funciones transaccionales de pedidos y endurecimiento público.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class PedidosTransaccionalesTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    [Fact]
    public Task Public_order_functions_exist() => InRollbackAsync(async sql =>
    {
        Assert.Equal(6L, await sql.ScalarAsync<long>(
            "SELECT count(*) FROM pg_proc WHERE proname IN ('fn_crear_pedido','fn_consultar_pedido_token','fn_convertir_reserva_venta','fn_liberar_reserva','fn_expirar_pedidos','fn_registrar_pago_mp') AND pronamespace = current_schema()::regnamespace"));
    });

    [Fact]
    public Task Public_role_cannot_call_inventory_authority() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync("GRANT rol_public TO CURRENT_USER; SET LOCAL ROLE rol_public;");
        var error = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => sql.ExecAsync(
            "SELECT fn_aplicar_movimiento(NULL, NULL, 'entrada', 1, 'prueba', 'qa', NULL)"));
        Assert.Equal("42501", error.SqlState);
    });

    [Fact]
    public Task Missing_token_returns_no_tracking_data() => InRollbackAsync(async sql =>
    {
        Assert.Equal(0L, await sql.ScalarAsync<long>(
            "SELECT count(*) FROM fn_consultar_pedido_token('abcdefghijklmnopqrstuvwxyz0123456789')"));
    });
}
