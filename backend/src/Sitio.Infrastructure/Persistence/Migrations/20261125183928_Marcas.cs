using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Marcas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "marca",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    logo_clave = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    logo_alt = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_marca", x => x.id);
                    table.CheckConstraint("ck_marca_logo_alt", "logo_alt IS NULL OR (logo_alt = btrim(logo_alt) AND char_length(logo_alt) BETWEEN 5 AND 150)");
                    table.CheckConstraint("ck_marca_logo_clave", "logo_clave IS NULL OR (btrim(logo_clave) <> '' AND char_length(logo_clave) <= 300)");
                    table.CheckConstraint("ck_marca_logo_con_alt", "(logo_clave IS NULL) = (logo_alt IS NULL)");
                    table.CheckConstraint("ck_marca_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 80");
                    table.CheckConstraint("ck_marca_orden", "orden >= 0");
                    table.CheckConstraint("ck_marca_slug", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$' AND char_length(slug) <= 80");
                });

            migrationBuilder.CreateIndex(
                name: "ix_marca_slug",
                table: "marca",
                column: "slug",
                unique: true);

            // Nombre único entre marcas ACTIVAS sin importar mayúsculas, acentos ni espacios:
            // "Truper" y "truper" chocan; una marca desactivada libera su nombre.
            migrationBuilder.Sql(SqlFunctions.CreateNormalizarNombre);
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ux_marca_nombre_activa ON marca (normalizar_nombre(nombre)) WHERE activa;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "marca");

            migrationBuilder.Sql(SqlFunctions.DropNormalizarNombre);
        }
    }
}
