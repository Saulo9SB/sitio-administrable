using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CatalogosSat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sat_regimen_fiscal",
                columns: table => new
                {
                    clave = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    aplica_fisica = table.Column<bool>(type: "boolean", nullable: false),
                    aplica_moral = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sat_regimen_fiscal", x => x.clave);
                });

            migrationBuilder.CreateTable(
                name: "sat_uso_cfdi",
                columns: table => new
                {
                    clave = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    aplica_fisica = table.Column<bool>(type: "boolean", nullable: false),
                    aplica_moral = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sat_uso_cfdi", x => x.clave);
                });

            migrationBuilder.CreateTable(
                name: "sat_regimen_fiscal_uso_cfdi",
                columns: table => new
                {
                    regimen_fiscal_clave = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    uso_cfdi_clave = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sat_regimen_fiscal_uso_cfdi", x => new { x.regimen_fiscal_clave, x.uso_cfdi_clave });
                    table.ForeignKey(
                        name: "fk_sat_regimen_fiscal_uso_cfdi_sat_regimen_fiscal_regimen_fisc",
                        column: x => x.regimen_fiscal_clave,
                        principalTable: "sat_regimen_fiscal",
                        principalColumn: "clave",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_sat_regimen_fiscal_uso_cfdi_sat_uso_cfdi_uso_cfdi_clave",
                        column: x => x.uso_cfdi_clave,
                        principalTable: "sat_uso_cfdi",
                        principalColumn: "clave",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sat_regimen_fiscal_uso_cfdi_uso_cfdi_clave",
                table: "sat_regimen_fiscal_uso_cfdi",
                column: "uso_cfdi_clave");

            // Semilla idempotente (DB-008). Ver Seeds/CatalogosSatSeed.cs.
            migrationBuilder.Sql(Seeds.CatalogosSatSeed.UpsertSql());
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sat_regimen_fiscal_uso_cfdi");

            migrationBuilder.DropTable(
                name: "sat_regimen_fiscal");

            migrationBuilder.DropTable(
                name: "sat_uso_cfdi");
        }
    }
}
