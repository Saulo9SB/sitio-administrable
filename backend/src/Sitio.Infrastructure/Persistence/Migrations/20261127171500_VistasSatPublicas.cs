using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// PUB-028: vistas públicas de regímenes fiscales y usos de CFDI para "Necesito factura". Solo
    /// SQL: no cambia el modelo de EF, por eso no lleva archivo Designer ni toca el snapshot.
    /// </summary>
    [DbContext(typeof(SitioDbContext))]
    [Migration("20261127171500_VistasSatPublicas")]
    public partial class VistasSatPublicas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlRoles.CreateVistasSatPublicas);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlRoles.DropVistasSatPublicas);
        }
    }
}
