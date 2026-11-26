using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FnReintentarPago : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_pedido_sucursal_id",
                table: "pedido");

            migrationBuilder.CreateIndex(
                name: "ix_pedido_sucursal_entrega",
                table: "pedido",
                columns: new[] { "sucursal_id", "estado_entrega", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_pedido_sucursal_fecha",
                table: "pedido",
                columns: new[] { "sucursal_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_pedido_telefono",
                table: "pedido",
                column: "cliente_telefono");
            migrationBuilder.Sql(SqlRoles.CreateFnReintentarPago);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlRoles.DropFnReintentarPago);
            migrationBuilder.DropIndex(
                name: "ix_pedido_sucursal_entrega",
                table: "pedido");

            migrationBuilder.DropIndex(
                name: "ix_pedido_sucursal_fecha",
                table: "pedido");

            migrationBuilder.DropIndex(
                name: "ix_pedido_telefono",
                table: "pedido");

            migrationBuilder.CreateIndex(
                name: "ix_pedido_sucursal_id",
                table: "pedido",
                column: "sucursal_id");
        }
    }
}
