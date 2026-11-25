using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConfiguracionTienda : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "metodo_pago",
                columns: table => new
                {
                    clave = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    vencimiento_minutos = table.Column<int>(type: "integer", nullable: true),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_metodo_pago", x => x.clave);
                    table.CheckConstraint("ck_metodo_pago_clave", "clave IN ('tarjeta', 'efectivo_mostrador', 'efectivo_domicilio', 'spei')");
                    table.CheckConstraint("ck_metodo_pago_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 60");
                    table.CheckConstraint("ck_metodo_pago_orden", "orden >= 0");
                    table.CheckConstraint("ck_metodo_pago_vencimiento", "CASE WHEN clave = 'efectivo_domicilio' THEN vencimiento_minutos IS NULL ELSE coalesce(vencimiento_minutos BETWEEN 5 AND 10080, false) END");
                });

            migrationBuilder.CreateTable(
                name: "store_settings",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    tienda_abierta = table.Column<bool>(type: "boolean", nullable: false),
                    mensaje_cerrada = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    spei_banco = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    spei_titular = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    spei_clabe = table.Column<string>(type: "char(18)", nullable: true),
                    whatsapp_pedidos = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    umbral_pocas_existencias = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    limite_pedidos_por_ip = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_store_settings", x => x.id);
                    table.CheckConstraint("ck_store_settings_cerrada_con_mensaje", "tienda_abierta OR mensaje_cerrada IS NOT NULL");
                    table.CheckConstraint("ck_store_settings_limite_ip", "limite_pedidos_por_ip BETWEEN 1 AND 1000");
                    table.CheckConstraint("ck_store_settings_mensaje_cerrada", "mensaje_cerrada IS NULL OR (btrim(mensaje_cerrada) <> '' AND char_length(mensaje_cerrada) <= 200)");
                    table.CheckConstraint("ck_store_settings_singleton", "id = 1");
                    table.CheckConstraint("ck_store_settings_spei_banco", "spei_banco IS NULL OR (btrim(spei_banco) <> '' AND char_length(spei_banco) <= 60)");
                    table.CheckConstraint("ck_store_settings_spei_clabe", "spei_clabe IS NULL OR spei_clabe ~ '^[0-9]{18}$'");
                    table.CheckConstraint("ck_store_settings_spei_completo", "(spei_banco IS NULL) = (spei_titular IS NULL) AND (spei_titular IS NULL) = (spei_clabe IS NULL)");
                    table.CheckConstraint("ck_store_settings_spei_titular", "spei_titular IS NULL OR (btrim(spei_titular) <> '' AND char_length(spei_titular) <= 120)");
                    table.CheckConstraint("ck_store_settings_umbral", "umbral_pocas_existencias >= 0");
                    table.CheckConstraint("ck_store_settings_whatsapp_pedidos", "whatsapp_pedidos IS NULL OR whatsapp_pedidos ~ '^[1-9][0-9]{10,14}$'");
                });

            migrationBuilder.Sql(Seeds.CatalogosEmpresaTiendaSeed.TiendaSql());
            migrationBuilder.Sql(SqlFunctions.CreateTriggerRegistroUnico("store_settings"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropTriggerRegistroUnico("store_settings"));

            migrationBuilder.DropTable(
                name: "metodo_pago");

            migrationBuilder.DropTable(
                name: "store_settings");
        }
    }
}
