using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TemaPaletas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "paleta_tema",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    clave = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    color_marca = table.Column<string>(type: "char(7)", nullable: false),
                    color_acento = table.Column<string>(type: "char(7)", nullable: false),
                    es_predefinida = table.Column<bool>(type: "boolean", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_paleta_tema", x => x.id);
                    table.CheckConstraint("ck_paleta_tema_clave", "clave ~ '^[a-z0-9]+(-[a-z0-9]+)*$' AND char_length(clave) <= 40");
                    table.CheckConstraint("ck_paleta_tema_color_acento", "color_acento ~ '^#[0-9a-f]{6}$'");
                    table.CheckConstraint("ck_paleta_tema_color_marca", "color_marca ~ '^#[0-9a-f]{6}$'");
                    table.CheckConstraint("ck_paleta_tema_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 60");
                    table.CheckConstraint("ck_paleta_tema_orden", "orden >= 0");
                });

            migrationBuilder.CreateTable(
                name: "tema_configuracion",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    paleta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    color_marca = table.Column<string>(type: "char(7)", nullable: true),
                    color_acento = table.Column<string>(type: "char(7)", nullable: true),
                    logo_clave = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    logo_alt = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tema_configuracion", x => x.id);
                    table.CheckConstraint("ck_tema_configuracion_color_acento", "color_acento IS NULL OR color_acento ~ '^#[0-9a-f]{6}$'");
                    table.CheckConstraint("ck_tema_configuracion_color_marca", "color_marca IS NULL OR color_marca ~ '^#[0-9a-f]{6}$'");
                    table.CheckConstraint("ck_tema_configuracion_logo_alt", "logo_alt IS NULL OR (logo_alt = btrim(logo_alt) AND char_length(logo_alt) BETWEEN 5 AND 150)");
                    table.CheckConstraint("ck_tema_configuracion_logo_clave", "logo_clave IS NULL OR (btrim(logo_clave) <> '' AND char_length(logo_clave) <= 300)");
                    table.CheckConstraint("ck_tema_configuracion_logo_con_alt", "(logo_clave IS NULL) = (logo_alt IS NULL)");
                    table.CheckConstraint("ck_tema_configuracion_singleton", "id = 1");
                    table.ForeignKey(
                        name: "fk_tema_configuracion_paleta_tema_paleta_id",
                        column: x => x.paleta_id,
                        principalTable: "paleta_tema",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_paleta_tema_clave",
                table: "paleta_tema",
                column: "clave",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tema_configuracion_paleta_id",
                table: "tema_configuracion",
                column: "paleta_id");

            // Paletas predefinidas y configuración inicial apuntando a Base. Ver Seeds/TemaSeed.cs.
            migrationBuilder.Sql(Seeds.TemaSeed.UpsertSql());
            migrationBuilder.Sql(SqlFunctions.CreateImpedirBorrarPaletaPredefinida);
            migrationBuilder.Sql(SqlFunctions.CreateTriggerRegistroUnico("tema_configuracion"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropImpedirBorrarPaletaPredefinida);

            migrationBuilder.DropTable(
                name: "tema_configuracion");

            migrationBuilder.DropTable(
                name: "paleta_tema");
        }
    }
}
