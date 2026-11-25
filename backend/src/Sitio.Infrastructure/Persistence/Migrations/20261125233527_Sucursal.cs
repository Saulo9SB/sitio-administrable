using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Sucursal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sucursal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    abreviatura = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    direccion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    telefono = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    horario = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    mapa_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    codigo_postal = table.Column<string>(type: "char(5)", nullable: true),
                    encargado_id = table.Column<Guid>(type: "uuid", nullable: true),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sucursal", x => x.id);
                    table.CheckConstraint("ck_sucursal_abreviatura", "abreviatura ~ '^[A-Z0-9]{1,10}$'");
                    table.CheckConstraint("ck_sucursal_codigo_postal", "codigo_postal IS NULL OR codigo_postal ~ '^[0-9]{5}$'");
                    table.CheckConstraint("ck_sucursal_direccion", "direccion IS NULL OR (btrim(direccion) <> '' AND char_length(direccion) <= 200)");
                    table.CheckConstraint("ck_sucursal_horario", "horario IS NULL OR (btrim(horario) <> '' AND char_length(horario) <= 200)");
                    table.CheckConstraint("ck_sucursal_mapa_url", "mapa_url IS NULL OR (mapa_url LIKE 'https://_%' AND char_length(mapa_url) <= 500)");
                    table.CheckConstraint("ck_sucursal_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 100");
                    table.CheckConstraint("ck_sucursal_telefono", "telefono IS NULL OR telefono ~ '^[0-9]{10}$'");
                    table.ForeignKey(
                        name: "fk_sucursal_empresa_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresa",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sucursal_empresa_id_abreviatura",
                table: "sucursal",
                columns: new[] { "empresa_id", "abreviatura" },
                unique: true);
            migrationBuilder.Sql("CREATE UNIQUE INDEX ux_sucursal_empresa_nombre ON sucursal (empresa_id, normalizar_nombre(nombre));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX ux_sucursal_empresa_nombre;");
            migrationBuilder.DropTable(
                name: "sucursal");
        }
    }
}
