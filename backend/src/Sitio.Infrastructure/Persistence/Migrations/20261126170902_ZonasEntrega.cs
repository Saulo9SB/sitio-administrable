using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ZonasEntrega : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "zona_entrega",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sucursal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    costo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    minimo_compra = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_zona_entrega", x => x.id);
                    table.CheckConstraint("ck_zona_entrega_costo", "costo >= 0");
                    table.CheckConstraint("ck_zona_entrega_minimo", "minimo_compra >= 0");
                    table.CheckConstraint("ck_zona_entrega_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 80");
                    table.ForeignKey(
                        name: "fk_zona_entrega_sucursal_sucursal_id",
                        column: x => x.sucursal_id,
                        principalTable: "sucursal",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "zona_entrega_cp",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    zona_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cp = table.Column<string>(type: "char(5)", nullable: false),
                    colonia = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_zona_entrega_cp", x => x.id);
                    table.CheckConstraint("ck_zona_entrega_cp_colonia", "colonia IS NULL OR (btrim(colonia) <> '' AND char_length(colonia) <= 200)");
                    table.CheckConstraint("ck_zona_entrega_cp_formato", "cp ~ '^[0-9]{5}$'");
                    table.ForeignKey(
                        name: "fk_zona_entrega_cp_zona_entrega_zona_id",
                        column: x => x.zona_id,
                        principalTable: "zona_entrega",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_zona_entrega_nombre",
                table: "zona_entrega",
                columns: new[] { "sucursal_id", "nombre" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_zona_entrega_cp_cp",
                table: "zona_entrega_cp",
                column: "cp");

            migrationBuilder.CreateIndex(
                name: "ix_zona_entrega_cp_zona_id",
                table: "zona_entrega_cp",
                column: "zona_id");
            migrationBuilder.Sql(SqlFunctions.CreateZonaCpUnica);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropZonaCpUnica);
            migrationBuilder.DropTable(
                name: "zona_entrega_cp");

            migrationBuilder.DropTable(
                name: "zona_entrega");
        }
    }
}
