using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Content;
using Sitio.Domain.Productos;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>
/// DB-049: catálogo de marcas. El nombre único normalizado entre activas es un índice sobre
/// <c>normalizar_nombre(nombre)</c> que crea la migración con SQL (EF Core no modela índices
/// sobre expresiones).
/// </summary>
internal sealed class MarcaConfiguration : IEntityTypeConfiguration<Marca>
{
    public void Configure(EntityTypeBuilder<Marca> builder)
    {
        builder.ToTable("marca", t =>
        {
            t.HasCheckConstraint("ck_marca_nombre", SqlChecks.Required("nombre", 1, Marca.NombreMaxLength));
            t.HasCheckConstraint("ck_marca_slug", string.Create(
                CultureInfo.InvariantCulture,
                $"slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$' AND char_length(slug) <= {Marca.SlugMaxLength}"));
            t.HasCheckConstraint("ck_marca_orden", "orden >= 0");
            t.HasCheckConstraint("ck_marca_logo_clave", SqlChecks.Optional("logo_clave", ImageLimits.KeyMaxLength));
            t.HasCheckConstraint("ck_marca_logo_alt",
                SqlChecks.Optional("logo_alt", ImageLimits.AltMinLength, ImageLimits.AltMaxLength));
            t.HasCheckConstraint("ck_marca_logo_con_alt", SqlChecks.BothOrNeither("logo_clave", "logo_alt"));
        });

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Nombre).HasMaxLength(Marca.NombreMaxLength).IsRequired();
        builder.Property(m => m.Slug).HasMaxLength(Marca.SlugMaxLength).IsRequired();
        // Sin default en la BD: con "true" por defecto EF Core no distinguiría "false" de "sin asignar".
        builder.Property(m => m.Activa);
        builder.Property(m => m.LogoClave).HasMaxLength(ImageLimits.KeyMaxLength);
        builder.Property(m => m.LogoAlt).HasMaxLength(ImageLimits.AltMaxLength);
        // Slug único entre TODAS las marcas, activas o no: una URL publicada nunca cambia de dueño.
        builder.HasIndex(m => m.Slug).IsUnique();
        builder.ConfigureAuditColumns();
    }
}
