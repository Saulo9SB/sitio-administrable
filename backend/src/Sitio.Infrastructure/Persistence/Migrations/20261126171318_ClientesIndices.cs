using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClientesIndices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "ix_cliente_contacto_cliente_id1",
                table: "cliente_contacto",
                newName: "ux_contacto_principal");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "ux_contacto_principal",
                table: "cliente_contacto",
                newName: "ix_cliente_contacto_cliente_id1");
        }
    }
}
