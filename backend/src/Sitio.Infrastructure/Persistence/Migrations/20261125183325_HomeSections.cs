using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HomeSections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "section",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    layout = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "grid"),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_visible = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_section", x => x.id);
                    table.CheckConstraint("ck_section_description", "description IS NULL OR (btrim(description) <> '' AND char_length(description) <= 2000)");
                    table.CheckConstraint("ck_section_layout", "layout IN ('grid', 'carousel', 'alternating')");
                    table.CheckConstraint("ck_section_sort_order", "sort_order > 0");
                    table.CheckConstraint("ck_section_title", "title IS NULL OR (btrim(title) <> '' AND char_length(title) <= 120)");
                });

            migrationBuilder.CreateTable(
                name: "section_image",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    section_id = table.Column<Guid>(type: "uuid", nullable: false),
                    image_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    alt_text = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    caption = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    width = table.Column<int>(type: "integer", nullable: false),
                    height = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_section_image", x => x.id);
                    table.CheckConstraint("ck_section_image_alt_text", "alt_text = btrim(alt_text) AND char_length(alt_text) BETWEEN 5 AND 150");
                    table.CheckConstraint("ck_section_image_caption", "caption IS NULL OR (btrim(caption) <> '' AND char_length(caption) <= 300)");
                    table.CheckConstraint("ck_section_image_dimensiones", "width > 0 AND height > 0");
                    table.CheckConstraint("ck_section_image_image_key", "image_key = btrim(image_key) AND char_length(image_key) BETWEEN 1 AND 300");
                    table.CheckConstraint("ck_section_image_sort_order", "sort_order > 0");
                    table.ForeignKey(
                        name: "fk_section_image_section_section_id",
                        column: x => x.section_id,
                        principalTable: "section",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_section_image_section_id",
                table: "section_image",
                column: "section_id");

            // Órdenes únicos y DIFERIBLES (se revisan al confirmar la transacción): reordenar
            // intercambia posiciones fila por fila sin chocar a mitad del camino (RN-12, RN-S05).
            // EF Core no modela restricciones diferibles, por eso van con SQL directo.
            migrationBuilder.Sql(
                "ALTER TABLE section ADD CONSTRAINT uq_section_sort_order UNIQUE (sort_order) DEFERRABLE INITIALLY DEFERRED;");
            migrationBuilder.Sql(
                "ALTER TABLE section_image ADD CONSTRAINT uq_section_image_section_id_sort_order UNIQUE (section_id, sort_order) DEFERRABLE INITIALLY DEFERRED;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "section_image");

            migrationBuilder.DropTable(
                name: "section");
        }
    }
}
