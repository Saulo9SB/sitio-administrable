using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Sitio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AuditLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_log",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    entidad = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    entidad_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    accion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    antes = table.Column<string>(type: "jsonb", nullable: true),
                    despues = table.Column<string>(type: "jsonb", nullable: true),
                    usuario = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ocurrido_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_log", x => x.id);
                    table.CheckConstraint("ck_audit_log_accion", "accion IN ('alta', 'cambio', 'desactivacion', 'reactivacion', 'baja')");
                    table.CheckConstraint("ck_audit_log_entidad", "entidad ~ '^[a-z][a-z0-9_]*$'");
                    table.CheckConstraint("ck_audit_log_entidad_id", "entidad_id = btrim(entidad_id) AND char_length(entidad_id) BETWEEN 1 AND 64");
                    table.CheckConstraint("ck_audit_log_estados", "CASE accion WHEN 'alta' THEN antes IS NULL AND despues IS NOT NULL WHEN 'baja' THEN antes IS NOT NULL AND despues IS NULL ELSE antes IS NOT NULL AND despues IS NOT NULL END");
                    table.CheckConstraint("ck_audit_log_usuario", "usuario = btrim(usuario) AND char_length(usuario) BETWEEN 1 AND 100");
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_entidad_entidad_id_ocurrido_at",
                table: "audit_log",
                columns: new[] { "entidad", "entidad_id", "ocurrido_at" },
                descending: new[] { false, false, true });

            migrationBuilder.Sql(SqlFunctions.CreateAuditLogSoloAgregar);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlFunctions.DropAuditLogSoloAgregar);

            migrationBuilder.DropTable(
                name: "audit_log");
        }
    }
}
