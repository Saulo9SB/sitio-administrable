using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HomeSiteSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "site_settings",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    objective = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    hero_image_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    hero_image_alt = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_site_settings", x => x.id);
                    table.CheckConstraint("ck_site_settings_hero_con_alt", "(hero_image_key IS NULL) = (hero_image_alt IS NULL)");
                    table.CheckConstraint("ck_site_settings_hero_image_alt", "hero_image_alt IS NULL OR (hero_image_alt = btrim(hero_image_alt) AND char_length(hero_image_alt) BETWEEN 5 AND 150)");
                    table.CheckConstraint("ck_site_settings_hero_image_key", "hero_image_key IS NULL OR (btrim(hero_image_key) <> '' AND char_length(hero_image_key) <= 300)");
                    table.CheckConstraint("ck_site_settings_objective", "objective = btrim(objective) AND char_length(objective) BETWEEN 10 AND 1000");
                    table.CheckConstraint("ck_site_settings_singleton", "id = 1");
                    table.CheckConstraint("ck_site_settings_title", "title = btrim(title) AND char_length(title) BETWEEN 3 AND 120");
                });

            // Registro único (RN-01): la fila se crea aquí y la API solo la edita. Ver Seeds/ContentSeed.cs.
            migrationBuilder.Sql(Seeds.ContentSeed.SiteSettingsSql);
            migrationBuilder.Sql(SqlFunctions.CreateImpedirBorrarRegistroUnico);
            migrationBuilder.Sql(SqlFunctions.CreateTriggerRegistroUnico("site_settings"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "site_settings");

            migrationBuilder.Sql(SqlFunctions.DropImpedirBorrarRegistroUnico);
        }
    }
}
