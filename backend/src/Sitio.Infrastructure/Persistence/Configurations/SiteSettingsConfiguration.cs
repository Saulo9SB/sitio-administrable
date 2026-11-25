using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Content;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>DB-004: configuración del Home, registro único (id = 1).</summary>
internal sealed class SiteSettingsConfiguration : IEntityTypeConfiguration<SiteSettings>
{
    public void Configure(EntityTypeBuilder<SiteSettings> builder)
    {
        builder.ToTable("site_settings", t =>
        {
            t.HasCheckConstraint("ck_site_settings_singleton", SqlChecks.Singleton());
            t.HasCheckConstraint("ck_site_settings_title",
                SqlChecks.Required("title", SiteSettings.TitleMinLength, SiteSettings.TitleMaxLength));
            t.HasCheckConstraint("ck_site_settings_objective",
                SqlChecks.Required("objective", SiteSettings.ObjectiveMinLength, SiteSettings.ObjectiveMaxLength));
            t.HasCheckConstraint("ck_site_settings_hero_image_key", SqlChecks.Optional("hero_image_key", ImageLimits.KeyMaxLength));
            t.HasCheckConstraint("ck_site_settings_hero_image_alt",
                SqlChecks.Optional("hero_image_alt", ImageLimits.AltMinLength, ImageLimits.AltMaxLength));
            t.HasCheckConstraint("ck_site_settings_hero_con_alt", SqlChecks.BothOrNeither("hero_image_key", "hero_image_alt"));
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Title).HasMaxLength(SiteSettings.TitleMaxLength).IsRequired();
        builder.Property(s => s.Objective).HasMaxLength(SiteSettings.ObjectiveMaxLength).IsRequired();
        builder.Property(s => s.HeroImageKey).HasMaxLength(ImageLimits.KeyMaxLength);
        builder.Property(s => s.HeroImageAlt).HasMaxLength(ImageLimits.AltMaxLength);
        builder.ConfigureAuditColumns();
    }
}
