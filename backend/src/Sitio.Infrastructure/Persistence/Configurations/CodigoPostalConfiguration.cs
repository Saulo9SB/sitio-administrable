using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Sat;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>DB-010: catálogo SEPOMEX. La consulta típica es por CP; el índice único evita duplicar al reimportar.</summary>
internal sealed class CodigoPostalConfiguration : IEntityTypeConfiguration<CodigoPostal>
{
    public void Configure(EntityTypeBuilder<CodigoPostal> builder)
    {
        builder.ToTable("codigo_postal", t => t.HasCheckConstraint("ck_codigo_postal_formato", "cp ~ '^[0-9]{5}$'"));
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).UseIdentityAlwaysColumn();
        builder.Property(c => c.Cp).HasMaxLength(5).IsFixedLength();
        builder.Property(c => c.Asentamiento).HasMaxLength(CodigoPostal.AsentamientoMaxLength).IsRequired();
        builder.Property(c => c.TipoAsentamiento).HasMaxLength(CodigoPostal.TipoMaxLength).IsRequired();
        builder.Property(c => c.Municipio).HasMaxLength(CodigoPostal.MunicipioMaxLength).IsRequired();
        builder.Property(c => c.Estado).HasMaxLength(CodigoPostal.EstadoMaxLength).IsRequired();
        builder.Property(c => c.Ciudad).HasMaxLength(CodigoPostal.CiudadMaxLength);
        builder.HasIndex(c => new { c.Cp, c.Asentamiento, c.TipoAsentamiento, c.Municipio })
            .IsUnique()
            .HasDatabaseName("ux_codigo_postal_asentamiento");
    }
}
