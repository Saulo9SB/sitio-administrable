using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// DB-045: guardia de convertir/liberar por movimientos del pedido (no por estado_pago) y EXECUTE
    /// para la API del admin; DB-041/DB-043: el pago convierte antes de marcar pagado y el cron ignora
    /// cancelados; DB-040/PUB-032: seguimiento por token con lista blanca e instrucciones.
    /// </summary>
    public partial class GuardiaReservasYSeguimientoPedido : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.ReemplazarFuncionesReservaPedido);
            migrationBuilder.Sql(SqlFunctions.ReemplazarFnRegistrarPagoMp);
            migrationBuilder.Sql(SqlFunctions.ReemplazarFnExpirarPedidos);
            migrationBuilder.Sql(SqlFunctions.CreateFnConsultarPedidoTokenV2);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.RestaurarFnConsultarPedidoToken);
            migrationBuilder.Sql(OrReplace(SqlFunctions.CreateFnExpirarPedidos));
            migrationBuilder.Sql(OrReplace(SqlFunctions.CreateFnRegistrarPagoMp));
            migrationBuilder.Sql(
                $"REVOKE EXECUTE ON FUNCTION fn_convertir_reserva_venta(uuid,text), fn_liberar_reserva(uuid,text) FROM {SqlRoles.AdminApi};");
            migrationBuilder.Sql(OrReplace(SqlFunctions.CreateFuncionesReservaPedido));
        }

        private static string OrReplace(string sql) =>
            sql.Replace("CREATE FUNCTION", "CREATE OR REPLACE FUNCTION", System.StringComparison.Ordinal);
    }
}
