using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UnidadMedida : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "unidad_medida",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    clave = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    nombre = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    abreviatura = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    nombre_plural = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    clave_unidad_sat = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    acepta_decimales = table.Column<bool>(type: "boolean", nullable: false),
                    decimales = table.Column<short>(type: "smallint", nullable: false),
                    cantidad_minima = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    incremento = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_unidad_medida", x => x.id);
                    table.CheckConstraint("ck_unidad_medida_abreviatura", "abreviatura = btrim(abreviatura) AND char_length(abreviatura) BETWEEN 1 AND 10");
                    table.CheckConstraint("ck_unidad_medida_cantidades", "cantidad_minima > 0 AND incremento > 0");
                    table.CheckConstraint("ck_unidad_medida_clave", "clave = upper(btrim(clave)) AND char_length(clave) BETWEEN 1 AND 10");
                    table.CheckConstraint("ck_unidad_medida_decimales", "decimales BETWEEN 0 AND 3");
                    table.CheckConstraint("ck_unidad_medida_enteros", "acepta_decimales OR decimales = 0");
                    table.CheckConstraint("ck_unidad_medida_incremento_precision", "(NOT acepta_decimales AND cantidad_minima = trunc(cantidad_minima) AND incremento = trunc(incremento)) OR acepta_decimales");
                    table.CheckConstraint("ck_unidad_medida_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 50");
                    table.CheckConstraint("ck_unidad_medida_plural", "nombre_plural IS NULL OR (nombre_plural = btrim(nombre_plural) AND char_length(nombre_plural) <= 50)");
                    table.ForeignKey(
                        name: "fk_unidad_medida_sat_clave_unidad_clave_unidad_sat",
                        column: x => x.clave_unidad_sat,
                        principalTable: "sat_clave_unidad",
                        principalColumn: "clave",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_unidad_medida_clave",
                table: "unidad_medida",
                column: "clave",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_unidad_medida_clave_unidad_sat",
                table: "unidad_medida",
                column: "clave_unidad_sat");

            migrationBuilder.CreateIndex(
                name: "ix_unidad_medida_nombre",
                table: "unidad_medida",
                column: "nombre",
                unique: true);

            migrationBuilder.Sql(Sitio.Infrastructure.Persistence.Seeds.UnidadesMedidaSeed.UpsertSql());
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "unidad_medida");
        }
    }
}
