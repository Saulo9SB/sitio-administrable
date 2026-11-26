using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VistaAvisoPrivacidad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlRoles.CreateVistaAvisoPrivacidad);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlRoles.DropVistaAvisoPrivacidad);
        }
    }
}
