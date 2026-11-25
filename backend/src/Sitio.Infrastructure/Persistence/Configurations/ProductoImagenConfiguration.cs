using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Content;
using Sitio.Domain.Productos;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>DB-022: imágenes del producto. Máximo 5 (trigger) y una principal (índice único parcial).</summary>
internal sealed class ProductoImagenConfiguration : IEntityTypeConfiguration<ProductoImagen>
{
    public void Configure(EntityTypeBuilder<ProductoImagen> builder)
    {
        builder.ToTable("producto_imagen", t =>
        {
            t.HasCheckConstraint("ck_producto_imagen_imagen_clave", SqlChecks.Required("imagen_clave", 1, ImageLimits.KeyMaxLength));
            t.HasCheckConstraint("ck_producto_imagen_texto_alternativo",
                SqlChecks.Required("texto_alternativo", ImageLimits.AltMinLength, ImageLimits.AltMaxLength));
            t.HasCheckConstraint("ck_producto_imagen_orden", SqlChecks.Positive("orden"));
            t.HasCheckConstraint("ck_producto_imagen_dimensiones", "ancho > 0 AND alto > 0");
        });

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.ImagenClave).HasMaxLength(ImageLimits.KeyMaxLength).IsRequired();
        builder.Property(i => i.TextoAlternativo).HasMaxLength(ImageLimits.AltMaxLength).IsRequired();
        builder.HasIndex(i => i.ProductoId).IsUnique().HasFilter("es_principal").HasDatabaseName("ux_producto_imagen_principal");
        builder.HasOne<Producto>().WithMany().HasForeignKey(i => i.ProductoId).OnDelete(DeleteBehavior.Cascade);
        builder.ConfigureAuditColumns();
    }
}
