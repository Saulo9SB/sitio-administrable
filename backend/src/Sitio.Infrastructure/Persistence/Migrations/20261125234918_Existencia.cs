using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Existencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "existencia",
                columns: table => new
                {
                    producto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    almacen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false, defaultValue: 0m),
                    reservado = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false, defaultValue: 0m),
                    minimo = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false, defaultValue: 0m),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_existencia", x => new { x.producto_id, x.almacen_id });
                    table.CheckConstraint("ck_existencia_minimo", "minimo >= 0");
                    table.CheckConstraint("ck_existencia_reservado", "reservado >= 0");
                    table.CheckConstraint("ck_existencia_reservado_stock", "reservado <= stock");
                    table.CheckConstraint("ck_existencia_stock", "stock >= 0");
                    table.ForeignKey(
                        name: "fk_existencia_almacen_almacen_id",
                        column: x => x.almacen_id,
                        principalTable: "almacen",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_existencia_productos_producto_id",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_existencia_almacen_id",
                table: "existencia",
                column: "almacen_id");

            // Disponible = físico − reservado (D-42). Vista porque PostgreSQL 11 no tiene columnas generadas.
            migrationBuilder.Sql("CREATE VIEW v_existencia AS SELECT producto_id, almacen_id, stock, reservado, stock - reservado AS disponible, minimo, updated_at FROM existencia;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW v_existencia;");

            migrationBuilder.DropTable(
                name: "existencia");
        }
    }
}
