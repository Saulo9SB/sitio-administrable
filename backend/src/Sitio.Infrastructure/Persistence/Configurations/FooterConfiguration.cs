using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Content;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>DB-006: footer, registro único (id = 1) con campos opcionales (RN-17 a RN-24).</summary>
internal sealed class FooterSettingsConfiguration : IEntityTypeConfiguration<FooterSettings>
{
    public void Configure(EntityTypeBuilder<FooterSettings> builder)
    {
        builder.ToTable("footer_settings", t =>
        {
            t.HasCheckConstraint("ck_footer_settings_singleton", SqlChecks.Singleton());
            t.HasCheckConstraint("ck_footer_settings_logo_image_key", SqlChecks.Optional("logo_image_key", ImageLimits.KeyMaxLength));
            t.HasCheckConstraint("ck_footer_settings_logo_alt",
                SqlChecks.Optional("logo_alt", ImageLimits.AltMinLength, ImageLimits.AltMaxLength));
            t.HasCheckConstraint("ck_footer_settings_logo_con_alt", SqlChecks.BothOrNeither("logo_image_key", "logo_alt"));
            t.HasCheckConstraint("ck_footer_settings_tagline", SqlChecks.Optional("tagline", FooterSettings.TaglineMaxLength));
            t.HasCheckConstraint("ck_footer_settings_phone", string.Create(
                CultureInfo.InvariantCulture, $"phone IS NULL OR phone ~ '^[0-9]{{{FooterSettings.PhoneLength}}}$'"));
            // Formato básico (algo@algo.dominio, sin espacios); la validación completa es de la API.
            t.HasCheckConstraint("ck_footer_settings_email", string.Create(
                CultureInfo.InvariantCulture,
                $"email IS NULL OR (email ~ '^[^@[:space:]]+@[^@[:space:]]+\\.[^@[:space:]]+$' AND char_length(email) <= {FooterSettings.EmailMaxLength})"));
            t.HasCheckConstraint("ck_footer_settings_address", SqlChecks.Optional("address", FooterSettings.AddressMaxLength));
            t.HasCheckConstraint("ck_footer_settings_maps_url", SqlChecks.OptionalHttps("maps_url", FooterSettings.UrlMaxLength));
            // Código de país + número (E.164 sin '+'): de 11 a 15 dígitos, sin empezar en 0.
            t.HasCheckConstraint("ck_footer_settings_whatsapp_number", string.Create(
                CultureInfo.InvariantCulture,
                $"whatsapp_number IS NULL OR whatsapp_number ~ '^[1-9][0-9]{{10,{FooterSettings.WhatsappMaxDigits - 1}}}$'"));
            t.HasCheckConstraint("ck_footer_settings_whatsapp_message",
                SqlChecks.Optional("whatsapp_message", FooterSettings.WhatsappMessageMaxLength));
            // Un mensaje predefinido sin número no tiene a dónde ir.
            t.HasCheckConstraint("ck_footer_settings_whatsapp_mensaje_con_numero",
                "whatsapp_message IS NULL OR whatsapp_number IS NOT NULL");
            t.HasCheckConstraint("ck_footer_settings_business_hours",
                SqlChecks.Optional("business_hours", FooterSettings.BusinessHoursMaxLength));
            t.HasCheckConstraint("ck_footer_settings_copyright_name",
                SqlChecks.Optional("copyright_name", FooterSettings.CopyrightNameMaxLength));
            t.HasCheckConstraint("ck_footer_settings_privacy_notice",
                SqlChecks.Optional("privacy_notice", FooterSettings.PrivacyNoticeMaxLength));
        });

        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.LogoImageKey).HasMaxLength(ImageLimits.KeyMaxLength);
        builder.Property(f => f.LogoAlt).HasMaxLength(ImageLimits.AltMaxLength);
        builder.Property(f => f.Tagline).HasMaxLength(FooterSettings.TaglineMaxLength);
        builder.Property(f => f.Phone).HasMaxLength(FooterSettings.PhoneLength);
        builder.Property(f => f.Email).HasMaxLength(FooterSettings.EmailMaxLength);
        builder.Property(f => f.Address).HasMaxLength(FooterSettings.AddressMaxLength);
        builder.Property(f => f.MapsUrl).HasMaxLength(FooterSettings.UrlMaxLength);
        builder.Property(f => f.WhatsappNumber).HasMaxLength(FooterSettings.WhatsappMaxDigits);
        builder.Property(f => f.WhatsappMessage).HasMaxLength(FooterSettings.WhatsappMessageMaxLength);
        builder.Property(f => f.BusinessHours).HasMaxLength(FooterSettings.BusinessHoursMaxLength);
        builder.Property(f => f.CopyrightName).HasMaxLength(FooterSettings.CopyrightNameMaxLength);
        // text: el aviso de privacidad puede ser largo; el CHECK pone el tope.
        builder.Property(f => f.PrivacyNotice).HasColumnType("text");
        builder.ConfigureAuditColumns();
    }
}

/// <summary>DB-006: redes sociales del footer. Una por red, salvo "otra" (RN-22).</summary>
internal sealed class SocialLinkConfiguration : IEntityTypeConfiguration<SocialLink>
{
    public void Configure(EntityTypeBuilder<SocialLink> builder)
    {
        builder.ToTable("social_link", t =>
        {
            t.HasCheckConstraint("ck_social_link_network", LowercaseEnumConverter<SocialNetwork>.CheckIn("network"));
            t.HasCheckConstraint("ck_social_link_url", "url LIKE 'https://_%'");
            // La etiqueta existe solo para "otra" y ahí es obligatoria.
            t.HasCheckConstraint("ck_social_link_label", string.Create(
                CultureInfo.InvariantCulture,
                $"(network = 'otra') = (label IS NOT NULL) AND ({SqlChecks.Optional("label", SocialLink.LabelMaxLength)})"));
            t.HasCheckConstraint("ck_social_link_sort_order", SqlChecks.Positive("sort_order"));
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Network)
            .HasConversion<LowercaseEnumConverter<SocialNetwork>>()
            .HasMaxLength(LowercaseEnumConverter<SocialNetwork>.ColumnLength);
        builder.Property(s => s.Label).HasMaxLength(SocialLink.LabelMaxLength);
        builder.Property(s => s.Url).HasMaxLength(FooterSettings.UrlMaxLength).IsRequired();
        // Sin valor por defecto en la BD a propósito: con un default "true", EF Core no podría
        // distinguir "false" de "sin asignar" y guardaría la red como visible.
        builder.Property(s => s.IsVisible);
        builder.HasIndex(s => s.Network)
            .IsUnique()
            .HasFilter("network <> 'otra'")
            .HasDatabaseName("ux_social_link_network");
        builder.ConfigureAuditColumns();
    }
}
