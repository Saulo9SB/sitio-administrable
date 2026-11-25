using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RegimenCapital : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "regimen_capital",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    abreviatura = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_regimen_capital", x => x.id);
                    table.CheckConstraint("ck_regimen_capital_abreviatura", "abreviatura = btrim(abreviatura) AND char_length(abreviatura) BETWEEN 1 AND 30");
                    table.CheckConstraint("ck_regimen_capital_descripcion", "descripcion = btrim(descripcion) AND char_length(descripcion) BETWEEN 1 AND 120");
                    table.CheckConstraint("ck_regimen_capital_orden", "orden >= 0");
                });

            migrationBuilder.Sql(SqlFunctions.CreateNombreUnicoNormalizado("ux_regimen_capital_abreviatura", "regimen_capital", "abreviatura"));
            migrationBuilder.Sql(Seeds.CatalogosEmpresaTiendaSeed.RegimenCapitalSql());
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX ux_regimen_capital_abreviatura;");

            migrationBuilder.DropTable(
                name: "regimen_capital");
        }
    }
}
