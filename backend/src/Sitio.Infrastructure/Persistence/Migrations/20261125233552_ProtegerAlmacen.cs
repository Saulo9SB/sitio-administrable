using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProtegerAlmacen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.CreateProtegerAlmacen);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropProtegerAlmacen);
        }
    }
}
