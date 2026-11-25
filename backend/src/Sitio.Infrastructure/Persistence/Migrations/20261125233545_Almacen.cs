using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Almacen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "almacen",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sucursal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    es_principal = table.Column<bool>(type: "boolean", nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_almacen", x => x.id);
                    table.CheckConstraint("ck_almacen_codigo", "codigo ~ '^[A-Z0-9]{1,10}$'");
                    table.CheckConstraint("ck_almacen_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 100");
                    table.CheckConstraint("ck_almacen_principal_a01", "(codigo = 'A01') = es_principal");
                    table.ForeignKey(
                        name: "fk_almacen_sucursales_sucursal_id",
                        column: x => x.sucursal_id,
                        principalTable: "sucursal",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_almacen_sucursal_id_codigo",
                table: "almacen",
                columns: new[] { "sucursal_id", "codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_almacen_principal",
                table: "almacen",
                column: "sucursal_id",
                unique: true,
                filter: "es_principal");
            migrationBuilder.Sql(SqlFunctions.CreateAlmacenPrincipal);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropAlmacenPrincipal);
            migrationBuilder.DropTable(
                name: "almacen");
        }
    }
}
