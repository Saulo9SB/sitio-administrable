using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Pedidos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "pedido_folio_seq");

            migrationBuilder.CreateTable(
                name: "pedido",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    folio = table.Column<long>(type: "bigint", nullable: false, defaultValueSql: "nextval('pedido_folio_seq')"),
                    token = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, defaultValueSql: "translate(encode(gen_random_bytes(24), 'base64'), '+/', '-_')"),
                    sucursal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cliente_nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    cliente_telefono = table.Column<string>(type: "char(10)", nullable: false),
                    cliente_correo = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    notas = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    tipo_entrega = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    zona_entrega_id = table.Column<Guid>(type: "uuid", nullable: true),
                    direccion_entrega = table.Column<string>(type: "jsonb", nullable: true),
                    metodo_pago = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    estado_pago = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValueSql: "'pendiente'"),
                    estado_entrega = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValueSql: "'nuevo'"),
                    requiere_factura = table.Column<bool>(type: "boolean", nullable: false),
                    datos_factura = table.Column<string>(type: "jsonb", nullable: true),
                    subtotal = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    envio = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    total = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    paid_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pedido", x => x.id);
                    table.CheckConstraint("ck_pedido_correo", "cliente_correo IS NULL OR (btrim(cliente_correo) <> '' AND char_length(cliente_correo) <= 254)");
                    table.CheckConstraint("ck_pedido_domicilio", "tipo_entrega <> 'domicilio' OR (zona_entrega_id IS NOT NULL AND direccion_entrega IS NOT NULL)");
                    table.CheckConstraint("ck_pedido_efectivo_domicilio", "metodo_pago <> 'efectivo_domicilio' OR tipo_entrega = 'domicilio'");
                    table.CheckConstraint("ck_pedido_estado_entrega", "estado_entrega IN ('nuevo', 'en_preparacion', 'listo_para_recoger', 'en_camino', 'entregado', 'cancelado')");
                    table.CheckConstraint("ck_pedido_estado_pago", "estado_pago IN ('pendiente', 'pagado', 'vencido', 'pagado_tras_vencimiento', 'reembolsado')");
                    table.CheckConstraint("ck_pedido_factura", "NOT requiere_factura OR datos_factura IS NOT NULL");
                    table.CheckConstraint("ck_pedido_importes", "subtotal >= 0 AND envio >= 0 AND total = subtotal + envio");
                    table.CheckConstraint("ck_pedido_metodo_pago", "metodo_pago IN ('tarjeta', 'efectivo_mostrador', 'efectivo_domicilio', 'spei')");
                    table.CheckConstraint("ck_pedido_nombre", "cliente_nombre = btrim(cliente_nombre) AND char_length(cliente_nombre) BETWEEN 1 AND 150");
                    table.CheckConstraint("ck_pedido_notas", "notas IS NULL OR (btrim(notas) <> '' AND char_length(notas) <= 500)");
                    table.CheckConstraint("ck_pedido_pagado", "(estado_pago IN ('pagado', 'pagado_tras_vencimiento', 'reembolsado')) = (paid_at IS NOT NULL)");
                    table.CheckConstraint("ck_pedido_telefono", "cliente_telefono ~ '^[0-9]{10}$'");
                    table.CheckConstraint("ck_pedido_tipo_entrega", "tipo_entrega IN ('recoger', 'domicilio')");
                    table.CheckConstraint("ck_pedido_token", "char_length(token) >= 32 AND token ~ '^[A-Za-z0-9_-]+$'");
                    table.ForeignKey(
                        name: "fk_pedido_cliente_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pedido_sucursales_sucursal_id",
                        column: x => x.sucursal_id,
                        principalTable: "sucursal",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pedido_zonas_entrega_zona_entrega_id",
                        column: x => x.zona_entrega_id,
                        principalTable: "zona_entrega",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_pedido_cliente_id",
                table: "pedido",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "ix_pedido_sucursal_id",
                table: "pedido",
                column: "sucursal_id");

            migrationBuilder.CreateIndex(
                name: "ix_pedido_vencimiento",
                table: "pedido",
                column: "expires_at",
                filter: "estado_pago = 'pendiente' AND expires_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_pedido_zona_entrega_id",
                table: "pedido",
                column: "zona_entrega_id");

            migrationBuilder.CreateIndex(
                name: "ux_pedido_folio",
                table: "pedido",
                column: "folio",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_pedido_token",
                table: "pedido",
                column: "token",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pedido");

            migrationBuilder.DropSequence(
                name: "pedido_folio_seq");
        }
    }
}
