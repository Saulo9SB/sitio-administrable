using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Footer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "footer_settings",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    logo_image_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    logo_alt = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    tagline = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    phone = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    address = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    maps_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    whatsapp_number = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    whatsapp_message = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    business_hours = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    copyright_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    privacy_notice = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_footer_settings", x => x.id);
                    table.CheckConstraint("ck_footer_settings_address", "address IS NULL OR (btrim(address) <> '' AND char_length(address) <= 200)");
                    table.CheckConstraint("ck_footer_settings_business_hours", "business_hours IS NULL OR (btrim(business_hours) <> '' AND char_length(business_hours) <= 200)");
                    table.CheckConstraint("ck_footer_settings_copyright_name", "copyright_name IS NULL OR (btrim(copyright_name) <> '' AND char_length(copyright_name) <= 120)");
                    table.CheckConstraint("ck_footer_settings_email", "email IS NULL OR (email ~ '^[^@[:space:]]+@[^@[:space:]]+\\.[^@[:space:]]+$' AND char_length(email) <= 254)");
                    table.CheckConstraint("ck_footer_settings_logo_alt", "logo_alt IS NULL OR (logo_alt = btrim(logo_alt) AND char_length(logo_alt) BETWEEN 5 AND 150)");
                    table.CheckConstraint("ck_footer_settings_logo_con_alt", "(logo_image_key IS NULL) = (logo_alt IS NULL)");
                    table.CheckConstraint("ck_footer_settings_logo_image_key", "logo_image_key IS NULL OR (btrim(logo_image_key) <> '' AND char_length(logo_image_key) <= 300)");
                    table.CheckConstraint("ck_footer_settings_maps_url", "maps_url IS NULL OR (maps_url LIKE 'https://_%' AND char_length(maps_url) <= 500)");
                    table.CheckConstraint("ck_footer_settings_phone", "phone IS NULL OR phone ~ '^[0-9]{10}$'");
                    table.CheckConstraint("ck_footer_settings_privacy_notice", "privacy_notice IS NULL OR (btrim(privacy_notice) <> '' AND char_length(privacy_notice) <= 50000)");
                    table.CheckConstraint("ck_footer_settings_singleton", "id = 1");
                    table.CheckConstraint("ck_footer_settings_tagline", "tagline IS NULL OR (btrim(tagline) <> '' AND char_length(tagline) <= 160)");
                    table.CheckConstraint("ck_footer_settings_whatsapp_mensaje_con_numero", "whatsapp_message IS NULL OR whatsapp_number IS NOT NULL");
                    table.CheckConstraint("ck_footer_settings_whatsapp_message", "whatsapp_message IS NULL OR (btrim(whatsapp_message) <> '' AND char_length(whatsapp_message) <= 200)");
                    table.CheckConstraint("ck_footer_settings_whatsapp_number", "whatsapp_number IS NULL OR whatsapp_number ~ '^[1-9][0-9]{10,14}$'");
                });

            migrationBuilder.CreateTable(
                name: "social_link",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    network = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    label = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_visible = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_social_link", x => x.id);
                    table.CheckConstraint("ck_social_link_label", "(network = 'otra') = (label IS NOT NULL) AND (label IS NULL OR (btrim(label) <> '' AND char_length(label) <= 40))");
                    table.CheckConstraint("ck_social_link_network", "network IN ('facebook', 'instagram', 'tiktok', 'youtube', 'linkedin', 'x', 'otra')");
                    table.CheckConstraint("ck_social_link_sort_order", "sort_order > 0");
                    table.CheckConstraint("ck_social_link_url", "url LIKE 'https://_%'");
                });

            migrationBuilder.CreateIndex(
                name: "ux_social_link_network",
                table: "social_link",
                column: "network",
                unique: true,
                filter: "network <> 'otra'");

            // Registro único (RN-17): la fila se crea vacía aquí y la API solo la edita.
            migrationBuilder.Sql(Seeds.ContentSeed.FooterSettingsSql);
            migrationBuilder.Sql(SqlFunctions.CreateTriggerRegistroUnico("footer_settings"));

            // Orden de las redes, único y diferible para poder reordenar (ver DB-005).
            migrationBuilder.Sql(
                "ALTER TABLE social_link ADD CONSTRAINT uq_social_link_sort_order UNIQUE (sort_order) DEFERRABLE INITIALLY DEFERRED;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "footer_settings");

            migrationBuilder.DropTable(
                name: "social_link");
        }
    }
}
