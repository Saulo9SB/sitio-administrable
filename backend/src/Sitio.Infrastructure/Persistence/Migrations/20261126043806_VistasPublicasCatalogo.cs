using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <summary>DB-034: vistas públicas del catálogo (productos, categorías y estado de la tienda).</summary>
    public partial class VistasPublicasCatalogo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlRoles.CreateVistasPublicasCatalogo);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlRoles.DropVistasPublicasCatalogo);
        }
    }
}
