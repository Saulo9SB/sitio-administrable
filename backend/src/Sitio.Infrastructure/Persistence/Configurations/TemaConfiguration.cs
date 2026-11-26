using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Content;
using Sitio.Domain.Tema;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>DB-047: catálogo de paletas. Borrar una predefinida lo impide un trigger.</summary>
internal sealed class PaletaTemaConfiguration : IEntityTypeConfiguration<PaletaTema>
{
    /// <summary>Color <c>#rrggbb</c> en minúsculas: el mismo formato que acepta <c>@sitio/tema</c>.</summary>
    internal static string HexCheck(string column, bool optional = false) => optional
        ? $"{column} IS NULL OR {column} ~ '^#[0-9a-f]{{6}}$'"
        : $"{column} ~ '^#[0-9a-f]{{6}}$'";

    public void Configure(EntityTypeBuilder<PaletaTema> builder)
    {
        builder.ToTable("paleta_tema", t =>
        {
            t.HasCheckConstraint("ck_paleta_tema_clave", string.Create(
                CultureInfo.InvariantCulture,
                $"clave ~ '^[a-z0-9]+(-[a-z0-9]+)*$' AND char_length(clave) <= {PaletaTema.ClaveMaxLength}"));
            t.HasCheckConstraint("ck_paleta_tema_nombre", SqlChecks.Required("nombre", 1, PaletaTema.NombreMaxLength));
            t.HasCheckConstraint("ck_paleta_tema_color_marca", HexCheck("color_marca"));
            t.HasCheckConstraint("ck_paleta_tema_color_acento", HexCheck("color_acento"));
            t.HasCheckConstraint("ck_paleta_tema_orden", "orden >= 0");
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Clave).HasMaxLength(PaletaTema.ClaveMaxLength).IsRequired();
        builder.Property(p => p.Nombre).HasMaxLength(PaletaTema.NombreMaxLength).IsRequired();
        builder.Property(p => p.ColorMarca).HasColumnType("char(7)").IsRequired();
        builder.Property(p => p.ColorAcento).HasColumnType("char(7)").IsRequired();
        builder.HasIndex(p => p.Clave).IsUnique();
        builder.ConfigureAuditColumns();
    }
}

/// <summary>DB-047: identidad elegida, registro único (id = 1).</summary>
internal sealed class TemaConfiguracionConfiguration : IEntityTypeConfiguration<TemaConfiguracion>
{
    public void Configure(EntityTypeBuilder<TemaConfiguracion> builder)
    {
        builder.ToTable("tema_configuracion", t =>
        {
            t.HasCheckConstraint("ck_tema_configuracion_singleton", SqlChecks.Singleton());
            t.HasCheckConstraint("ck_tema_configuracion_color_marca", PaletaTemaConfiguration.HexCheck("color_marca", optional: true));
            t.HasCheckConstraint("ck_tema_configuracion_color_acento", PaletaTemaConfiguration.HexCheck("color_acento", optional: true));
            t.HasCheckConstraint("ck_tema_configuracion_logo_clave", SqlChecks.Optional("logo_clave", ImageLimits.KeyMaxLength));
            // API-069: el alt del logo de identidad admite de 3 a 150 caracteres (no el mínimo general de 5).
            t.HasCheckConstraint("ck_tema_configuracion_logo_alt",
                SqlChecks.Optional("logo_alt", TemaConfiguracion.LogoAltMinLength, TemaConfiguracion.LogoAltMaxLength));
            t.HasCheckConstraint("ck_tema_configuracion_logo_con_alt", SqlChecks.BothOrNeither("logo_clave", "logo_alt"));
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.ColorMarca).HasColumnType("char(7)");
        builder.Property(c => c.ColorAcento).HasColumnType("char(7)");
        builder.Property(c => c.LogoClave).HasMaxLength(ImageLimits.KeyMaxLength);
        builder.Property(c => c.LogoAlt).HasMaxLength(TemaConfiguracion.LogoAltMaxLength);
        // RESTRICT: no se puede borrar la paleta que está en uso.
        builder.HasOne<PaletaTema>().WithMany().HasForeignKey(c => c.PaletaId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditColumns();
    }
}
