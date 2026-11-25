using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Producto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "producto",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sku = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    codigo_barras = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: true),
                    nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    slug = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    descripcion_corta = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    descripcion = table.Column<string>(type: "text", nullable: true),
                    precio = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    clave_prod_serv = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    unidad_medida_id = table.Column<Guid>(type: "uuid", nullable: true),
                    objeto_impuesto = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    tasa_iva = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: true),
                    vender_en_linea = table.Column<bool>(type: "boolean", nullable: false),
                    published_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_producto", x => x.id);
                    table.CheckConstraint("ck_producto_barcode", "codigo_barras IS NULL OR codigo_barras ~ '^[0-9]{8,14}$'");
                    table.CheckConstraint("ck_producto_descripcion_corta", "descripcion_corta IS NULL OR (btrim(descripcion_corta) <> '' AND char_length(descripcion_corta) <= 160)");
                    table.CheckConstraint("ck_producto_estado", "estado IN ('borrador','publicado','inactivo')");
                    table.CheckConstraint("ck_producto_iva", "tasa_iva IS NULL OR tasa_iva IN (0,0.08,0.16)");
                    table.CheckConstraint("ck_producto_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 120");
                    table.CheckConstraint("ck_producto_objeto", "objeto_impuesto IS NULL OR objeto_impuesto IN ('01','02','03')");
                    table.CheckConstraint("ck_producto_precio", "precio IS NULL OR precio > 0");
                    table.CheckConstraint("ck_producto_sku", "sku ~ '^P-[0-9]{6}$'");
                    table.CheckConstraint("ck_producto_slug", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$' AND char_length(slug) <= 120");
                    table.ForeignKey(
                        name: "fk_producto_sat_clave_prod_serv_clave_prod_serv",
                        column: x => x.clave_prod_serv,
                        principalTable: "sat_clave_prod_serv",
                        principalColumn: "clave",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_producto_unidades_medida_unidad_medida_id",
                        column: x => x.unidad_medida_id,
                        principalTable: "unidad_medida",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_producto_clave_prod_serv",
                table: "producto",
                column: "clave_prod_serv");

            migrationBuilder.CreateIndex(
                name: "ix_producto_codigo_barras",
                table: "producto",
                column: "codigo_barras",
                unique: true,
                filter: "codigo_barras IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_producto_sku",
                table: "producto",
                column: "sku",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_producto_slug",
                table: "producto",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_producto_unidad_medida_id",
                table: "producto",
                column: "unidad_medida_id");

            migrationBuilder.Sql("CREATE SEQUENCE sku_seq START WITH 123;");
            migrationBuilder.Sql("ALTER TABLE producto ALTER COLUMN sku SET DEFAULT 'P-' || lpad(nextval('sku_seq')::text, 6, '0');");
            migrationBuilder.Sql("CREATE UNIQUE INDEX ux_producto_nombre_activo ON producto (normalizar_nombre(nombre)) WHERE estado <> 'inactivo';");
            migrationBuilder.Sql("CREATE FUNCTION impedir_cambiar_sku_producto() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF OLD.sku IS DISTINCT FROM NEW.sku THEN RAISE EXCEPTION 'El SKU no se puede modificar.' USING ERRCODE = 'restrict_violation'; END IF; RETURN NEW; END; $$; CREATE TRIGGER tg_producto_sku_inmutable BEFORE UPDATE OF sku ON producto FOR EACH ROW EXECUTE FUNCTION impedir_cambiar_sku_producto();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE producto ALTER COLUMN sku DROP DEFAULT; DROP TRIGGER tg_producto_sku_inmutable ON producto; DROP FUNCTION impedir_cambiar_sku_producto(); DROP SEQUENCE sku_seq;");
            migrationBuilder.DropTable(
                name: "producto");
        }
    }
}
