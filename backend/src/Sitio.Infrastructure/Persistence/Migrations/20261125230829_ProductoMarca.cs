using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductoMarca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "producto_marca",
                columns: table => new
                {
                    producto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    marca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_producto_marca", x => new { x.producto_id, x.marca_id });
                    table.CheckConstraint("ck_producto_marca_orden", "orden > 0");
                    table.ForeignKey(
                        name: "fk_producto_marca_marca_marca_id",
                        column: x => x.marca_id,
                        principalTable: "marca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_producto_marca_producto_producto_id",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_producto_marca_marca_id",
                table: "producto_marca",
                column: "marca_id");
            migrationBuilder.Sql("ALTER TABLE producto_marca ADD CONSTRAINT uq_producto_marca_producto_id_orden UNIQUE (producto_id, orden) DEFERRABLE INITIALLY DEFERRED;");
            migrationBuilder.Sql(SqlFunctions.CreateMarcaActivaEnProducto);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropMarcaActivaEnProducto);

            migrationBuilder.DropTable(
                name: "producto_marca");
        }
    }
}
