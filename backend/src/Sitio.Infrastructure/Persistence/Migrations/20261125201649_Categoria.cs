using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Categoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "categoria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    mostrar_en_menu = table.Column<bool>(type: "boolean", nullable: false),
                    clave_prod_serv_sugerida = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    unidad_medida_sugerida_id = table.Column<Guid>(type: "uuid", nullable: true),
                    objeto_impuesto_sugerido = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    tasa_iva_sugerida = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categoria", x => x.id);
                    table.CheckConstraint("ck_categoria_iva", "tasa_iva_sugerida IS NULL OR tasa_iva_sugerida IN (0,0.08,0.16)");
                    table.CheckConstraint("ck_categoria_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 80");
                    table.CheckConstraint("ck_categoria_objeto", "objeto_impuesto_sugerido IS NULL OR objeto_impuesto_sugerido IN ('01','02','03')");
                    table.CheckConstraint("ck_categoria_orden", "orden >= 0");
                    table.CheckConstraint("ck_categoria_slug", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$' AND char_length(slug) <= 80");
                    table.ForeignKey(
                        name: "fk_categoria_sat_clave_prod_serv_clave_prod_serv_sugerida",
                        column: x => x.clave_prod_serv_sugerida,
                        principalTable: "sat_clave_prod_serv",
                        principalColumn: "clave",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_categoria_unidades_medida_unidad_medida_sugerida_id",
                        column: x => x.unidad_medida_sugerida_id,
                        principalTable: "unidad_medida",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "ix_categoria_clave_prod_serv_sugerida",
                table: "categoria",
                column: "clave_prod_serv_sugerida");

            migrationBuilder.CreateIndex(
                name: "ix_categoria_nombre",
                table: "categoria",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_categoria_slug",
                table: "categoria",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_categoria_unidad_medida_sugerida_id",
                table: "categoria",
                column: "unidad_medida_sugerida_id");

            migrationBuilder.Sql(Sitio.Infrastructure.Persistence.Seeds.CategoriaSeed.UpsertSql());
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "categoria");
        }
    }
}
