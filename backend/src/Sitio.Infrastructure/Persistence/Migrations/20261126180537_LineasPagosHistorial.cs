using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LineasPagosHistorial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "historial_pedido",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false),
                    campo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    valor_anterior = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    valor_nuevo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    motivo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    usuario = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ocurrido_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_historial_pedido", x => x.id);
                    table.CheckConstraint("ck_historial_pedido_campo", "campo IN ('estado_pago', 'estado_entrega')");
                    table.ForeignKey(
                        name: "fk_historial_pedido_pedidos_pedido_id",
                        column: x => x.pedido_id,
                        principalTable: "pedido",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "linea_pedido",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false),
                    producto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    sku = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    unidad = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    clave_prod_serv = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    precio_unitario = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    cantidad = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    subtotal = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_linea_pedido", x => x.id);
                    table.CheckConstraint("ck_linea_pedido_cantidad", "cantidad > 0");
                    table.CheckConstraint("ck_linea_pedido_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 200");
                    table.CheckConstraint("ck_linea_pedido_precio", "precio_unitario >= 0");
                    table.CheckConstraint("ck_linea_pedido_subtotal", "subtotal = round(precio_unitario * cantidad, 2)");
                    table.ForeignKey(
                        name: "fk_linea_pedido_pedidos_pedido_id",
                        column: x => x.pedido_id,
                        principalTable: "pedido",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_linea_pedido_productos_producto_id",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "pago",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false),
                    metodo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    proveedor = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    proveedor_pago_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    estado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    monto = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    referencia = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    raw = table.Column<string>(type: "jsonb", nullable: true),
                    usuario = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pago", x => x.id);
                    table.CheckConstraint("ck_pago_estado", "estado IN ('aprobado', 'pendiente', 'rechazado', 'cancelado')");
                    table.CheckConstraint("ck_pago_mercado_pago_id", "proveedor <> 'mercado_pago' OR proveedor_pago_id IS NOT NULL");
                    table.CheckConstraint("ck_pago_metodo", "metodo IN ('tarjeta', 'efectivo_mostrador', 'efectivo_domicilio', 'spei')");
                    table.CheckConstraint("ck_pago_monto", "monto > 0");
                    table.CheckConstraint("ck_pago_proveedor", "proveedor IN ('mercado_pago', 'manual')");
                    table.CheckConstraint("ck_pago_referencia", "referencia IS NULL OR (btrim(referencia) <> '' AND char_length(referencia) <= 100)");
                    table.ForeignKey(
                        name: "fk_pago_pedidos_pedido_id",
                        column: x => x.pedido_id,
                        principalTable: "pedido",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "linea_suministro",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    linea_id = table.Column<Guid>(type: "uuid", nullable: false),
                    almacen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cantidad = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_linea_suministro", x => x.id);
                    table.CheckConstraint("ck_linea_suministro_cantidad", "cantidad > 0");
                    table.ForeignKey(
                        name: "fk_linea_suministro_almacen_almacen_id",
                        column: x => x.almacen_id,
                        principalTable: "almacen",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_linea_suministro_linea_pedido_linea_id",
                        column: x => x.linea_id,
                        principalTable: "linea_pedido",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "reembolso",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pago_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    motivo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    proveedor_reembolso_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    usuario = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reembolso", x => x.id);
                    table.CheckConstraint("ck_reembolso_monto", "monto > 0");
                    table.CheckConstraint("ck_reembolso_motivo", "motivo = btrim(motivo) AND char_length(motivo) BETWEEN 1 AND 200");
                    table.ForeignKey(
                        name: "fk_reembolso_pago_pago_id",
                        column: x => x.pago_id,
                        principalTable: "pago",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_historial_pedido_pedido",
                table: "historial_pedido",
                columns: new[] { "pedido_id", "ocurrido_at" });

            migrationBuilder.CreateIndex(
                name: "ix_linea_pedido_producto_id",
                table: "linea_pedido",
                column: "producto_id");

            migrationBuilder.CreateIndex(
                name: "ux_linea_pedido_producto",
                table: "linea_pedido",
                columns: new[] { "pedido_id", "producto_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_linea_suministro_almacen_id",
                table: "linea_suministro",
                column: "almacen_id");

            migrationBuilder.CreateIndex(
                name: "ux_linea_suministro_almacen",
                table: "linea_suministro",
                columns: new[] { "linea_id", "almacen_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_pago_pedido_id",
                table: "pago",
                column: "pedido_id");

            migrationBuilder.CreateIndex(
                name: "ux_pago_proveedor_pago_id",
                table: "pago",
                column: "proveedor_pago_id",
                unique: true,
                filter: "proveedor_pago_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_reembolso_pago_id",
                table: "reembolso",
                column: "pago_id");

            migrationBuilder.CreateIndex(
                name: "ux_reembolso_proveedor_id",
                table: "reembolso",
                column: "proveedor_reembolso_id",
                unique: true,
                filter: "proveedor_reembolso_id IS NOT NULL");
            migrationBuilder.Sql(SqlFunctions.CreateLineaInmutable);
            migrationBuilder.Sql(SqlFunctions.CreateHistorialPedido);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropHistorialPedido);
            migrationBuilder.Sql(SqlFunctions.DropLineaInmutable);
            migrationBuilder.DropTable(
                name: "historial_pedido");

            migrationBuilder.DropTable(
                name: "linea_suministro");

            migrationBuilder.DropTable(
                name: "reembolso");

            migrationBuilder.DropTable(
                name: "linea_pedido");

            migrationBuilder.DropTable(
                name: "pago");
        }
    }
}
