using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <summary>API-024: máximo de imágenes por sección protegido en la BD (trigger, mismo patrón que producto_imagen).</summary>
    public partial class LimiteImagenesSeccion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.CreateLimitarImagenesSeccion(Sitio.Domain.Content.Section.MaxImagesPerSection));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropLimitarImagenesSeccion);
        }
    }
}