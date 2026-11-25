using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductoImagen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "producto_imagen",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    producto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    imagen_clave = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    texto_alternativo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    es_principal = table.Column<bool>(type: "boolean", nullable: false),
                    ancho = table.Column<int>(type: "integer", nullable: false),
                    alto = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_producto_imagen", x => x.id);
                    table.CheckConstraint("ck_producto_imagen_dimensiones", "ancho > 0 AND alto > 0");
                    table.CheckConstraint("ck_producto_imagen_imagen_clave", "imagen_clave = btrim(imagen_clave) AND char_length(imagen_clave) BETWEEN 1 AND 300");
                    table.CheckConstraint("ck_producto_imagen_orden", "orden > 0");
                    table.CheckConstraint("ck_producto_imagen_texto_alternativo", "texto_alternativo = btrim(texto_alternativo) AND char_length(texto_alternativo) BETWEEN 5 AND 150");
                    table.ForeignKey(
                        name: "fk_producto_imagen_producto_producto_id",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_producto_imagen_principal",
                table: "producto_imagen",
                column: "producto_id",
                unique: true,
                filter: "es_principal");

            migrationBuilder.Sql("ALTER TABLE producto_imagen ADD CONSTRAINT uq_producto_imagen_producto_id_orden UNIQUE (producto_id, orden) DEFERRABLE INITIALLY DEFERRED;");
            migrationBuilder.Sql(SqlFunctions.CreateLimitarImagenesProducto(Sitio.Domain.Productos.ProductoImagen.MaxPorProducto));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropLimitarImagenesProducto);

            migrationBuilder.DropTable(
                name: "producto_imagen");
        }
    }
}
