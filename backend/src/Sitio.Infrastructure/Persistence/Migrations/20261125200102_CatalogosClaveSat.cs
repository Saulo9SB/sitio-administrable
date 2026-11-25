using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CatalogosClaveSat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sat_clave_prod_serv",
                columns: table => new
                {
                    clave = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sat_clave_prod_serv", x => x.clave);
                    table.CheckConstraint("ck_sat_clave_prod_serv_clave", "clave ~ '^[0-9]{8}$'");
                    table.CheckConstraint("ck_sat_clave_prod_serv_descripcion", "btrim(descripcion) <> '' AND char_length(descripcion) <= 1000");
                });

            migrationBuilder.CreateTable(
                name: "sat_clave_unidad",
                columns: table => new
                {
                    clave = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    simbolo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    activa = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sat_clave_unidad", x => x.clave);
                    table.CheckConstraint("ck_sat_clave_unidad_clave", "clave = btrim(clave) AND char_length(clave) BETWEEN 1 AND 3");
                    table.CheckConstraint("ck_sat_clave_unidad_nombre", "btrim(nombre) <> '' AND char_length(nombre) <= 100");
                    table.CheckConstraint("ck_sat_clave_unidad_simbolo", "simbolo IS NULL OR (btrim(simbolo) <> '' AND char_length(simbolo) <= 20)");
                });

            migrationBuilder.Sql(Sitio.Infrastructure.Persistence.Seeds.CatalogosClaveSatSeed.UpsertSql());

            migrationBuilder.Sql("CREATE INDEX ix_sat_clave_prod_serv_descripcion_trgm ON sat_clave_prod_serv USING gin (lower(descripcion) gin_trgm_ops);");
            migrationBuilder.Sql("CREATE INDEX ix_sat_clave_prod_serv_clave_trgm ON sat_clave_prod_serv USING gin (clave gin_trgm_ops);");
            migrationBuilder.Sql("CREATE INDEX ix_sat_clave_unidad_nombre_trgm ON sat_clave_unidad USING gin (lower(nombre) gin_trgm_ops);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sat_clave_prod_serv");

            migrationBuilder.DropTable(
                name: "sat_clave_unidad");
        }
    }
}
