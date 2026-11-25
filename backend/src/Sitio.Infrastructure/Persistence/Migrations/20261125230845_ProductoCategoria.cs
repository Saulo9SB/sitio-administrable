using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductoCategoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "producto_categoria",
                columns: table => new
                {
                    producto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    categoria_id = table.Column<Guid>(type: "uuid", nullable: false),
                    es_principal = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_producto_categoria", x => new { x.producto_id, x.categoria_id });
                    table.ForeignKey(
                        name: "fk_producto_categoria_categoria_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categoria",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_producto_categoria_productos_producto_id",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_producto_categoria_categoria_id",
                table: "producto_categoria",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ux_producto_categoria_principal",
                table: "producto_categoria",
                column: "producto_id",
                unique: true,
                filter: "es_principal");

            // Producto sin columna categoria_id previa (DB-020 se hizo ya con D-54): no hay datos que mover.
            migrationBuilder.Sql(SqlFunctions.CreateValidarCategoriasProducto);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropValidarCategoriasProducto);

            migrationBuilder.DropTable(
                name: "producto_categoria");
        }
    }
}
