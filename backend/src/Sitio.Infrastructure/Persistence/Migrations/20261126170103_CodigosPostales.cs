using Microsoft.EntityFrameworkCore.Migrations;
using Sitio.Infrastructure.Persistence.Seeds;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CodigosPostales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "codigo_postal",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    cp = table.Column<string>(type: "character(5)", fixedLength: true, maxLength: 5, nullable: false),
                    asentamiento = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    tipo_asentamiento = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    municipio = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    estado = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ciudad = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_codigo_postal", x => x.id);
                    table.CheckConstraint("ck_codigo_postal_formato", "cp ~ '^[0-9]{5}$'");
                });

            migrationBuilder.CreateIndex(
                name: "ux_codigo_postal_asentamiento",
                table: "codigo_postal",
                columns: new[] { "cp", "asentamiento", "tipo_asentamiento", "municipio" },
                unique: true);
            migrationBuilder.Sql(CodigosPostalesSeed.UpsertSql());
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "codigo_postal");
        }
    }
}
