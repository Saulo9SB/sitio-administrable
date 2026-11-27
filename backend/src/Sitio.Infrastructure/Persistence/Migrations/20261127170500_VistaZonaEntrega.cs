using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// PUB-026: vista pública de zonas de entrega para el checkout. Solo SQL: no cambia el modelo de
    /// EF, por eso no lleva archivo Designer ni toca el snapshot.
    /// </summary>
    [DbContext(typeof(SitioDbContext))]
    [Migration("20261127170500_VistaZonaEntrega")]
    public partial class VistaZonaEntrega : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlRoles.CreateVistaZonaEntrega);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlRoles.DropVistaZonaEntrega);
        }
    }
}
