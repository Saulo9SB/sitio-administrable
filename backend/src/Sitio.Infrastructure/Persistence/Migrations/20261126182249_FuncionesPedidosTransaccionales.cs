using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FuncionesPedidosTransaccionales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.CreateFnCrearPedido);
            migrationBuilder.Sql(SqlFunctions.CreateFnConsultarPedidoToken);
            migrationBuilder.Sql(SqlFunctions.CreateFuncionesReservaPedido);
            migrationBuilder.Sql(SqlFunctions.CreateFnExpirarPedidos);
            migrationBuilder.Sql(SqlFunctions.CreateFnRegistrarPagoMp);

            // Las funciones públicas reciben solo a través de sus roles mínimos.
            migrationBuilder.Sql(SqlRoles.HardeningPedidosSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropFnRegistrarPagoMp);
            migrationBuilder.Sql(SqlFunctions.DropFnExpirarPedidos);
            migrationBuilder.Sql(SqlFunctions.DropFuncionesReservaPedido);
            migrationBuilder.Sql(SqlFunctions.DropFnConsultarPedidoToken);
            migrationBuilder.Sql(SqlFunctions.DropFnCrearPedido);
        }
    }
}
