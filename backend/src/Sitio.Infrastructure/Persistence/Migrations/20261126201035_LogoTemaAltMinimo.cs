using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LogoTemaAltMinimo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_tema_configuracion_logo_alt",
                table: "tema_configuracion");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tema_configuracion_logo_alt",
                table: "tema_configuracion",
                sql: "logo_alt IS NULL OR (logo_alt = btrim(logo_alt) AND char_length(logo_alt) BETWEEN 3 AND 150)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_tema_configuracion_logo_alt",
                table: "tema_configuracion");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tema_configuracion_logo_alt",
                table: "tema_configuracion",
                sql: "logo_alt IS NULL OR (logo_alt = btrim(logo_alt) AND char_length(logo_alt) BETWEEN 5 AND 150)");
        }
    }
}
