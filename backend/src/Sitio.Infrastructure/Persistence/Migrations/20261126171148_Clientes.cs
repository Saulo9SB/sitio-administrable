using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Clientes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tipo_venta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    clave = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    es_credito = table.Column<bool>(type: "boolean", nullable: false),
                    dias_credito = table.Column<int>(type: "integer", nullable: false),
                    metodo_pago_sat = table.Column<string>(type: "char(3)", nullable: false),
                    forma_pago_sat = table.Column<string>(type: "char(2)", nullable: true),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tipo_venta", x => x.id);
                    table.CheckConstraint("ck_tipo_venta_clave", "clave ~ '^[A-Z0-9]{1,10}$'");
                    table.CheckConstraint("ck_tipo_venta_dias", "dias_credito >= 0 AND (es_credito OR dias_credito = 0)");
                    table.CheckConstraint("ck_tipo_venta_forma_pago", "forma_pago_sat IS NULL OR forma_pago_sat ~ '^[0-9]{2}$'");
                    table.CheckConstraint("ck_tipo_venta_metodo", "(es_credito AND metodo_pago_sat = 'PPD') OR (NOT es_credito AND metodo_pago_sat = 'PUE')");
                    table.CheckConstraint("ck_tipo_venta_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 60");
                });

            migrationBuilder.CreateTable(
                name: "cliente",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    telefono = table.Column<string>(type: "char(10)", nullable: false),
                    nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    es_generico = table.Column<bool>(type: "boolean", nullable: false),
                    tipo_venta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_persona = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: true),
                    razon_social = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    regimen_capital_id = table.Column<Guid>(type: "uuid", nullable: true),
                    regimen_fiscal = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    uso_cfdi = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    calle = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    no_exterior = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    no_interior = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    colonia = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ciudad = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    estado = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    codigo_postal = table.Column<string>(type: "char(5)", nullable: true),
                    pais = table.Column<string>(type: "char(3)", nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    datos_por_revisar = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cliente", x => x.id);
                    table.CheckConstraint("ck_cliente_calle", "calle IS NULL OR (btrim(calle) <> '' AND char_length(calle) <= 100)");
                    table.CheckConstraint("ck_cliente_capital_solo_moral", "tipo_persona = 'moral' OR regimen_capital_id IS NULL");
                    table.CheckConstraint("ck_cliente_ciudad", "ciudad IS NULL OR (btrim(ciudad) <> '' AND char_length(ciudad) <= 120)");
                    table.CheckConstraint("ck_cliente_colonia", "colonia IS NULL OR (btrim(colonia) <> '' AND char_length(colonia) <= 200)");
                    table.CheckConstraint("ck_cliente_cp", "codigo_postal IS NULL OR codigo_postal ~ '^[0-9]{5}$'");
                    table.CheckConstraint("ck_cliente_estado", "estado IS NULL OR (btrim(estado) <> '' AND char_length(estado) <= 60)");
                    table.CheckConstraint("ck_cliente_fiscal", "es_generico OR (tipo_persona IS NOT NULL AND rfc IS NOT NULL AND razon_social IS NOT NULL AND regimen_fiscal IS NOT NULL AND uso_cfdi IS NOT NULL AND codigo_postal IS NOT NULL AND rfc <> 'XAXX010101000')");
                    table.CheckConstraint("ck_cliente_generico", "NOT es_generico OR (rfc = 'XAXX010101000' AND razon_social = 'PUBLICO EN GENERAL' AND regimen_fiscal = '616' AND uso_cfdi = 'S01' AND tipo_persona IS NULL AND regimen_capital_id IS NULL)");
                    table.CheckConstraint("ck_cliente_no_exterior", "no_exterior IS NULL OR (btrim(no_exterior) <> '' AND char_length(no_exterior) <= 20)");
                    table.CheckConstraint("ck_cliente_no_interior", "no_interior IS NULL OR (btrim(no_interior) <> '' AND char_length(no_interior) <= 20)");
                    table.CheckConstraint("ck_cliente_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 150");
                    table.CheckConstraint("ck_cliente_pais", "pais ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("ck_cliente_razon_social", "razon_social IS NULL OR (razon_social = upper(razon_social) AND razon_social = btrim(razon_social) AND char_length(razon_social) BETWEEN 1 AND 254)");
                    table.CheckConstraint("ck_cliente_rfc_formato", "rfc IS NULL OR rfc ~ '^[A-ZÑ&]{3,4}[0-9]{6}[A-Z0-9]{3}$'");
                    table.CheckConstraint("ck_cliente_rfc_longitud", "es_generico OR (tipo_persona = 'moral' AND char_length(rfc) = 12) OR (tipo_persona = 'fisica' AND char_length(rfc) = 13)");
                    table.CheckConstraint("ck_cliente_telefono", "telefono ~ '^[0-9]{10}$'");
                    table.CheckConstraint("ck_cliente_tipo_persona", "tipo_persona IS NULL OR tipo_persona IN ('fisica', 'moral')");
                    table.ForeignKey(
                        name: "fk_cliente_regimenes_capital_regimen_capital_id",
                        column: x => x.regimen_capital_id,
                        principalTable: "regimen_capital",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cliente_sat_regimen_fiscal_regimen_fiscal",
                        column: x => x.regimen_fiscal,
                        principalTable: "sat_regimen_fiscal",
                        principalColumn: "clave",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cliente_sat_uso_cfdi_uso_cfdi",
                        column: x => x.uso_cfdi,
                        principalTable: "sat_uso_cfdi",
                        principalColumn: "clave",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cliente_tipos_venta_tipo_venta_id",
                        column: x => x.tipo_venta_id,
                        principalTable: "tipo_venta",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cliente_contacto",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    telefono = table.Column<string>(type: "char(10)", nullable: true),
                    correo = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    recibe_facturas = table.Column<bool>(type: "boolean", nullable: false),
                    es_principal = table.Column<bool>(type: "boolean", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cliente_contacto", x => x.id);
                    table.CheckConstraint("ck_contacto_correo", "correo IS NULL OR (char_length(correo) <= 254 AND correo ~ '^[^@[:space:]]+@[^@[:space:]]+\\.[^@[:space:]]+$')");
                    table.CheckConstraint("ck_contacto_estado", "estado IN ('aprobado', 'pendiente', 'rechazado')");
                    table.CheckConstraint("ck_contacto_facturas_correo", "NOT recibe_facturas OR correo IS NOT NULL");
                    table.CheckConstraint("ck_contacto_medio", "telefono IS NOT NULL OR correo IS NOT NULL");
                    table.CheckConstraint("ck_contacto_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 150");
                    table.CheckConstraint("ck_contacto_telefono", "telefono IS NULL OR telefono ~ '^[0-9]{10}$'");
                    table.ForeignKey(
                        name: "fk_cliente_contacto_cliente_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_cliente_regimen_capital_id",
                table: "cliente",
                column: "regimen_capital_id");

            migrationBuilder.CreateIndex(
                name: "ix_cliente_regimen_fiscal",
                table: "cliente",
                column: "regimen_fiscal");

            migrationBuilder.CreateIndex(
                name: "ix_cliente_tipo_venta_id",
                table: "cliente",
                column: "tipo_venta_id");

            migrationBuilder.CreateIndex(
                name: "ix_cliente_uso_cfdi",
                table: "cliente",
                column: "uso_cfdi");

            migrationBuilder.CreateIndex(
                name: "ux_cliente_rfc",
                table: "cliente",
                column: "rfc",
                unique: true,
                filter: "NOT es_generico");

            migrationBuilder.CreateIndex(
                name: "ux_cliente_telefono",
                table: "cliente",
                column: "telefono",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cliente_contacto_cliente_id",
                table: "cliente_contacto",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "ix_cliente_contacto_cliente_id1",
                table: "cliente_contacto",
                column: "cliente_id",
                unique: true,
                filter: "es_principal");

            migrationBuilder.CreateIndex(
                name: "ux_contacto_telefono",
                table: "cliente_contacto",
                column: "telefono",
                unique: true,
                filter: "activo AND telefono IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_tipo_venta_clave",
                table: "tipo_venta",
                column: "clave",
                unique: true);
            migrationBuilder.Sql(SqlFunctions.CreateReglasCliente);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropReglasCliente);
            migrationBuilder.DropTable(
                name: "cliente_contacto");

            migrationBuilder.DropTable(
                name: "cliente");

            migrationBuilder.DropTable(
                name: "tipo_venta");
        }
    }
}
