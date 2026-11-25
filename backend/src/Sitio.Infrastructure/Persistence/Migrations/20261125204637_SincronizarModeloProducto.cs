using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SincronizarModeloProducto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_producto_estado",
                table: "producto");

            migrationBuilder.AddCheckConstraint(
                name: "ck_producto_estado",
                table: "producto",
                sql: "estado IN ('borrador', 'publicado', 'inactivo')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_producto_estado",
                table: "producto");

            migrationBuilder.AddCheckConstraint(
                name: "ck_producto_estado",
                table: "producto",
                sql: "estado IN ('borrador','publicado','inactivo')");
        }
    }
}
