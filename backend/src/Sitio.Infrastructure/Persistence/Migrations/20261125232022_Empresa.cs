using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Empresa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "empresa",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    abreviatura = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    razon_social = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    nombre_comercial = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    tipo_persona = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    regimen_fiscal = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    regimen_capital_id = table.Column<Guid>(type: "uuid", nullable: true),
                    uso_cfdi = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    codigo_postal_fiscal = table.Column<string>(type: "char(5)", nullable: false),
                    logo_clave = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    logo_alt = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_empresa", x => x.id);
                    table.CheckConstraint("ck_empresa_abreviatura", "abreviatura ~ '^[A-Z0-9]{1,10}$'");
                    table.CheckConstraint("ck_empresa_capital_solo_moral", "tipo_persona = 'moral' OR regimen_capital_id IS NULL");
                    table.CheckConstraint("ck_empresa_codigo_postal", "codigo_postal_fiscal ~ '^[0-9]{5}$'");
                    table.CheckConstraint("ck_empresa_logo_alt", "logo_alt IS NULL OR (logo_alt = btrim(logo_alt) AND char_length(logo_alt) BETWEEN 5 AND 150)");
                    table.CheckConstraint("ck_empresa_logo_clave", "logo_clave IS NULL OR (btrim(logo_clave) <> '' AND char_length(logo_clave) <= 300)");
                    table.CheckConstraint("ck_empresa_logo_con_alt", "(logo_clave IS NULL) = (logo_alt IS NULL)");
                    table.CheckConstraint("ck_empresa_nombre_comercial", "nombre_comercial IS NULL OR (btrim(nombre_comercial) <> '' AND char_length(nombre_comercial) <= 120)");
                    table.CheckConstraint("ck_empresa_razon_social", "razon_social = upper(razon_social) AND razon_social = btrim(razon_social) AND char_length(razon_social) BETWEEN 1 AND 254");
                    table.CheckConstraint("ck_empresa_rfc", "(tipo_persona = 'moral' AND char_length(rfc) = 12) OR (tipo_persona = 'fisica' AND char_length(rfc) = 13)");
                    table.CheckConstraint("ck_empresa_rfc_formato", "rfc ~ '^[A-ZÑ&]{3,4}[0-9]{6}[A-Z0-9]{3}$'");
                    table.CheckConstraint("ck_empresa_tipo_persona", "tipo_persona IN ('fisica', 'moral')");
                    table.ForeignKey(
                        name: "fk_empresa_regimenes_capital_regimen_capital_id",
                        column: x => x.regimen_capital_id,
                        principalTable: "regimen_capital",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_empresa_sat_regimen_fiscal_regimen_fiscal",
                        column: x => x.regimen_fiscal,
                        principalTable: "sat_regimen_fiscal",
                        principalColumn: "clave",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_empresa_sat_uso_cfdi_uso_cfdi",
                        column: x => x.uso_cfdi,
                        principalTable: "sat_uso_cfdi",
                        principalColumn: "clave",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_empresa_abreviatura",
                table: "empresa",
                column: "abreviatura",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_empresa_regimen_capital_id",
                table: "empresa",
                column: "regimen_capital_id");

            migrationBuilder.CreateIndex(
                name: "ix_empresa_regimen_fiscal",
                table: "empresa",
                column: "regimen_fiscal");

            migrationBuilder.CreateIndex(
                name: "ix_empresa_rfc",
                table: "empresa",
                column: "rfc",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_empresa_uso_cfdi",
                table: "empresa",
                column: "uso_cfdi");
            migrationBuilder.Sql(SqlFunctions.CreateValidarDatosFiscalesEmpresa);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropValidarDatosFiscalesEmpresa);
            migrationBuilder.DropTable(
                name: "empresa");
        }
    }
}
