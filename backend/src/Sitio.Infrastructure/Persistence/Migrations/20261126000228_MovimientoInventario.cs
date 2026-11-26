using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MovimientoInventario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "movimiento_inventario",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    sucursal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    almacen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    producto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    cantidad = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    motivo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    usuario = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ocurrido_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_movimiento_inventario", x => x.id);
                    table.CheckConstraint("ck_movimiento_inventario_ajuste_con_motivo", "tipo <> 'ajuste' OR motivo IS NOT NULL");
                    table.CheckConstraint("ck_movimiento_inventario_cantidad", "cantidad <> 0 AND (tipo = 'ajuste' OR cantidad > 0)");
                    table.CheckConstraint("ck_movimiento_inventario_motivo", "motivo IS NULL OR (btrim(motivo) <> '' AND char_length(motivo) <= 200)");
                    table.CheckConstraint("ck_movimiento_inventario_tipo", "tipo IN ('entrada', 'ajuste', 'reserva', 'liberacion', 'venta', 'entrega')");
                    table.CheckConstraint("ck_movimiento_inventario_usuario", "usuario = btrim(usuario) AND char_length(usuario) BETWEEN 1 AND 100");
                    table.ForeignKey(
                        name: "fk_movimiento_inventario_almacen_almacen_id",
                        column: x => x.almacen_id,
                        principalTable: "almacen",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_movimiento_inventario_productos_producto_id",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_movimiento_inventario_sucursales_sucursal_id",
                        column: x => x.sucursal_id,
                        principalTable: "sucursal",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_movimiento_inventario_almacen_id",
                table: "movimiento_inventario",
                column: "almacen_id");

            migrationBuilder.CreateIndex(
                name: "ix_movimiento_inventario_pedido_id",
                table: "movimiento_inventario",
                column: "pedido_id",
                filter: "pedido_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_movimiento_inventario_producto_id_almacen_id_ocurrido_at",
                table: "movimiento_inventario",
                columns: new[] { "producto_id", "almacen_id", "ocurrido_at" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "ix_movimiento_inventario_sucursal_id",
                table: "movimiento_inventario",
                column: "sucursal_id");

            migrationBuilder.Sql(SqlFunctions.CreateReglasMovimiento);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropReglasMovimiento);

            migrationBuilder.DropTable(
                name: "movimiento_inventario");
        }
    }
}
