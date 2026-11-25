using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Auditoria;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>
/// DB-033: bitácora de auditoría append-only. Un trigger impide UPDATE y DELETE
/// (<c>tg_audit_log_solo_agregar</c>) y <c>rol_admin_api</c> solo tiene SELECT e INSERT (DB-003).
/// </summary>
internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        var alta = LowercaseEnumConverter<AccionAuditoria>.DbValues[(int)AccionAuditoria.Alta];
        var baja = LowercaseEnumConverter<AccionAuditoria>.DbValues[(int)AccionAuditoria.Baja];

        builder.ToTable("audit_log", t =>
        {
            t.HasCheckConstraint("ck_audit_log_accion", LowercaseEnumConverter<AccionAuditoria>.CheckIn("accion"));
            t.HasCheckConstraint("ck_audit_log_entidad", "entidad ~ '^[a-z][a-z0-9_]*$'");
            t.HasCheckConstraint("ck_audit_log_entidad_id", SqlChecks.Required("entidad_id", 1, AuditLog.EntidadIdMaxLength));
            t.HasCheckConstraint("ck_audit_log_usuario", SqlChecks.Required("usuario", 1, AuditLog.UsuarioMaxLength));
            // Alta: solo "después". Baja: solo "antes". Cambios: ambos.
            t.HasCheckConstraint("ck_audit_log_estados",
                $"CASE accion WHEN '{alta}' THEN antes IS NULL AND despues IS NOT NULL " +
                $"WHEN '{baja}' THEN antes IS NOT NULL AND despues IS NULL " +
                "ELSE antes IS NOT NULL AND despues IS NOT NULL END");
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).UseIdentityAlwaysColumn();
        builder.Property(a => a.Entidad).HasMaxLength(AuditLog.EntidadMaxLength).IsRequired();
        builder.Property(a => a.EntidadId).HasMaxLength(AuditLog.EntidadIdMaxLength).IsRequired();
        builder.Property(a => a.Accion).HasConversion<LowercaseEnumConverter<AccionAuditoria>>()
            .HasMaxLength(LowercaseEnumConverter<AccionAuditoria>.ColumnLength).IsRequired();
        builder.Property(a => a.Antes).HasColumnType("jsonb");
        builder.Property(a => a.Despues).HasColumnType("jsonb");
        builder.Property(a => a.Usuario).HasMaxLength(AuditLog.UsuarioMaxLength).IsRequired();
        builder.Property(a => a.OcurridoAt).HasColumnType("timestamptz").HasDefaultValueSql("now()");
        // Historial de un registro, del más reciente al más antiguo.
        builder.HasIndex(a => new { a.Entidad, a.EntidadId, a.OcurridoAt }).IsDescending(false, false, true);
    }
}
