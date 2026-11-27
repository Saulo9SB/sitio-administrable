using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// API-057: surtir un pago tardío (vuelve a apartar y vende) y devolver al almacén la venta de un
    /// pedido cancelado. API-065: el historial del pedido registra el cambio de cliente (con nombres).
    /// </summary>
    public partial class PagoTardioReembolsoYClientePedido : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_historial_pedido_campo",
                table: "historial_pedido");

            migrationBuilder.AlterColumn<string>(
                name: "valor_nuevo",
                table: "historial_pedido",
                type: "character varying(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);

            migrationBuilder.AlterColumn<string>(
                name: "valor_anterior",
                table: "historial_pedido",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_historial_pedido_campo",
                table: "historial_pedido",
                sql: "campo IN ('estado_pago', 'estado_entrega', 'cliente')");

            migrationBuilder.Sql(SqlFunctions.CreateFnSurtirPagoTardio);
            migrationBuilder.Sql(SqlFunctions.CreateFnDevolverVentaPedido);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropFnSurtirYDevolverPedido);
            migrationBuilder.Sql("DELETE FROM historial_pedido WHERE campo = 'cliente';");

            migrationBuilder.DropCheckConstraint(
                name: "ck_historial_pedido_campo",
                table: "historial_pedido");

            migrationBuilder.AlterColumn<string>(
                name: "valor_nuevo",
                table: "historial_pedido",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(150)",
                oldMaxLength: 150);

            migrationBuilder.AlterColumn<string>(
                name: "valor_anterior",
                table: "historial_pedido",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(150)",
                oldMaxLength: 150,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_historial_pedido_campo",
                table: "historial_pedido",
                sql: "campo IN ('estado_pago', 'estado_entrega')");
        }
    }
}
