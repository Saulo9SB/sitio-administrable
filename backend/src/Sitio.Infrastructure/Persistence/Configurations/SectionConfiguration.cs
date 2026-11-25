using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Content;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>
/// DB-005: secciones e imágenes. Los órdenes únicos son restricciones <b>diferibles</b> que crea
/// la migración con SQL (EF Core no las modela): así un reordenamiento puede mover varias filas
/// en una transacción y la unicidad se revisa al confirmar.
/// </summary>
internal sealed class SectionConfiguration : IEntityTypeConfiguration<Section>
{
    public void Configure(EntityTypeBuilder<Section> builder)
    {
        builder.ToTable("section", t =>
        {
            t.HasCheckConstraint("ck_section_title", SqlChecks.Optional("title", Section.TitleMaxLength));
            t.HasCheckConstraint("ck_section_description", SqlChecks.Optional("description", Section.DescriptionMaxLength));
            t.HasCheckConstraint("ck_section_layout", LowercaseEnumConverter<SectionLayout>.CheckIn("layout"));
            t.HasCheckConstraint("ck_section_sort_order", SqlChecks.Positive("sort_order"));
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Title).HasMaxLength(Section.TitleMaxLength);
        builder.Property(s => s.Description).HasMaxLength(Section.DescriptionMaxLength);
        builder.Property(s => s.Layout)
            .HasConversion<LowercaseEnumConverter<SectionLayout>>()
            .HasMaxLength(LowercaseEnumConverter<SectionLayout>.ColumnLength)
            .HasDefaultValue(SectionLayout.Grid);
        builder.Property(s => s.IsVisible).HasDefaultValue(false);
        builder.HasMany(s => s.Images).WithOne().HasForeignKey(i => i.SectionId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Images).HasField("images");
        builder.ConfigureAuditColumns();
    }
}

internal sealed class SectionImageConfiguration : IEntityTypeConfiguration<SectionImage>
{
    public void Configure(EntityTypeBuilder<SectionImage> builder)
    {
        builder.ToTable("section_image", t =>
        {
            t.HasCheckConstraint("ck_section_image_image_key", SqlChecks.Required("image_key", 1, ImageLimits.KeyMaxLength));
            t.HasCheckConstraint("ck_section_image_alt_text",
                SqlChecks.Required("alt_text", ImageLimits.AltMinLength, ImageLimits.AltMaxLength));
            t.HasCheckConstraint("ck_section_image_caption", SqlChecks.Optional("caption", ImageLimits.CaptionMaxLength));
            t.HasCheckConstraint("ck_section_image_sort_order", SqlChecks.Positive("sort_order"));
            t.HasCheckConstraint("ck_section_image_dimensiones", "width > 0 AND height > 0");
        });

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.ImageKey).HasMaxLength(ImageLimits.KeyMaxLength).IsRequired();
        builder.Property(i => i.AltText).HasMaxLength(ImageLimits.AltMaxLength).IsRequired();
        builder.Property(i => i.Caption).HasMaxLength(ImageLimits.CaptionMaxLength);
        builder.ConfigureAuditColumns();
    }
}
