using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Common;

namespace Sitio.Infrastructure.Persistence;

/// <summary>
/// Configuración común de las columnas de auditoría. Cada configuración de una entidad
/// auditable la llama: <c>builder.ConfigureAuditColumns();</c>
/// </summary>
public static class AuditableEntityConfiguration
{
    public static EntityTypeBuilder<T> ConfigureAuditColumns<T>(this EntityTypeBuilder<T> builder)
        where T : AuditableEntity
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Property(e => e.CreatedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(e => e.UpdatedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(e => e.UpdatedBy).HasMaxLength(AuditableEntity.UpdatedByMaxLength).IsRequired();
        return builder;
    }
}
