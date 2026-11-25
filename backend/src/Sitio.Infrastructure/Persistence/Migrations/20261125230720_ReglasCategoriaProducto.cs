using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReglasCategoriaProducto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_categoria_nombre",
                table: "categoria");

            // Revisión de DB-019: nombre único sin importar mayúsculas ni acentos, entre activas (D-55).
            migrationBuilder.Sql(SqlFunctions.CreateNombreUnicoNormalizado(
                "ux_categoria_nombre_activa", "categoria", "nombre", "activa"));

            // DB-020: los SKU empiezan en P-000001 (la migración Producto arrancaba en 123, el ejemplo
            // del documento). Solo se reinicia si todavía no hay productos.
            migrationBuilder.Sql(
                """
                DO $$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM producto) THEN
                        ALTER SEQUENCE sku_seq MINVALUE 1 RESTART WITH 1;
                    END IF;
                END;
                $$;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_producto_clave_reservada",
                table: "producto",
                sql: "clave_prod_serv IS DISTINCT FROM '01010101'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_producto_descripcion",
                table: "producto",
                sql: "descripcion IS NULL OR (btrim(descripcion) <> '' AND char_length(descripcion) <= 5000)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_producto_iva_objeto",
                table: "producto",
                sql: "objeto_impuesto IS DISTINCT FROM '01' OR tasa_iva IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_producto_publicable",
                table: "producto",
                sql: "estado <> 'publicado' OR (precio IS NOT NULL AND clave_prod_serv IS NOT NULL AND unidad_medida_id IS NOT NULL AND objeto_impuesto IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_categoria_menu_activa",
                table: "categoria",
                sql: "activa OR NOT mostrar_en_menu");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_producto_clave_reservada",
                table: "producto");

            migrationBuilder.DropCheckConstraint(
                name: "ck_producto_descripcion",
                table: "producto");

            migrationBuilder.DropCheckConstraint(
                name: "ck_producto_iva_objeto",
                table: "producto");

            migrationBuilder.DropCheckConstraint(
                name: "ck_producto_publicable",
                table: "producto");

            migrationBuilder.DropCheckConstraint(
                name: "ck_categoria_menu_activa",
                table: "categoria");

            migrationBuilder.Sql("DROP INDEX ux_categoria_nombre_activa;");

            migrationBuilder.CreateIndex(
                name: "ix_categoria_nombre",
                table: "categoria",
                column: "nombre",
                unique: true);
        }
    }
}
