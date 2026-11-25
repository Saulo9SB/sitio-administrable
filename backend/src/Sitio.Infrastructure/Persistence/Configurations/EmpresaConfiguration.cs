using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Content;
using Sitio.Domain.Empresas;
using Sitio.Domain.Sat;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>
/// DB-012: empresa. Lo que cruza tablas (régimen fiscal y uso CFDI que apliquen al tipo de
/// persona) lo revisa el trigger <c>tg_empresa_datos_fiscales</c>.
/// </summary>
internal sealed class EmpresaConfiguration : IEntityTypeConfiguration<Empresa>
{
    public void Configure(EntityTypeBuilder<Empresa> builder)
    {
        var moral = LowercaseEnumConverter<TipoPersona>.DbValues[(int)TipoPersona.Moral];
        var fisica = LowercaseEnumConverter<TipoPersona>.DbValues[(int)TipoPersona.Fisica];

        builder.ToTable("empresa", t =>
        {
            t.HasCheckConstraint("ck_empresa_abreviatura", string.Create(
                CultureInfo.InvariantCulture, $"abreviatura ~ '^[A-Z0-9]{{1,{Empresa.AbreviaturaMaxLength}}}$'"));
            t.HasCheckConstraint("ck_empresa_razon_social", "razon_social = upper(razon_social) AND " +
                SqlChecks.Required("razon_social", 1, Empresa.RazonSocialMaxLength));
            t.HasCheckConstraint("ck_empresa_nombre_comercial", SqlChecks.Optional("nombre_comercial", Empresa.NombreComercialMaxLength));
            t.HasCheckConstraint("ck_empresa_tipo_persona", LowercaseEnumConverter<TipoPersona>.CheckIn("tipo_persona"));
            t.HasCheckConstraint("ck_empresa_rfc_formato", $"rfc ~ '{Empresa.RfcPattern}'");
            t.HasCheckConstraint("ck_empresa_rfc", string.Create(
                CultureInfo.InvariantCulture,
                $"(tipo_persona = '{moral}' AND char_length(rfc) = {Empresa.RfcMoralLength}) OR (tipo_persona = '{fisica}' AND char_length(rfc) = {Empresa.RfcFisicaLength})"));
            t.HasCheckConstraint("ck_empresa_capital_solo_moral", $"tipo_persona = '{moral}' OR regimen_capital_id IS NULL");
            t.HasCheckConstraint("ck_empresa_codigo_postal", "codigo_postal_fiscal ~ '^[0-9]{5}$'");
            t.HasCheckConstraint("ck_empresa_logo_clave", SqlChecks.Optional("logo_clave", ImageLimits.KeyMaxLength));
            t.HasCheckConstraint("ck_empresa_logo_alt", SqlChecks.Optional("logo_alt", ImageLimits.AltMinLength, ImageLimits.AltMaxLength));
            t.HasCheckConstraint("ck_empresa_logo_con_alt", SqlChecks.BothOrNeither("logo_clave", "logo_alt"));
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Abreviatura).HasMaxLength(Empresa.AbreviaturaMaxLength).IsRequired();
        builder.Property(e => e.RazonSocial).HasMaxLength(Empresa.RazonSocialMaxLength).IsRequired();
        builder.Property(e => e.NombreComercial).HasMaxLength(Empresa.NombreComercialMaxLength);
        builder.Property(e => e.TipoPersona).HasConversion<LowercaseEnumConverter<TipoPersona>>()
            .HasMaxLength(LowercaseEnumConverter<TipoPersona>.ColumnLength).IsRequired();
        builder.Property(e => e.Rfc).HasMaxLength(Empresa.RfcFisicaLength).IsRequired();
        builder.Property(e => e.RegimenFiscal).HasMaxLength(3).IsRequired();
        builder.Property(e => e.UsoCfdi).HasMaxLength(4).IsRequired();
        builder.Property(e => e.CodigoPostalFiscal).HasColumnType("char(5)").IsRequired();
        builder.Property(e => e.LogoClave).HasMaxLength(ImageLimits.KeyMaxLength);
        builder.Property(e => e.LogoAlt).HasMaxLength(ImageLimits.AltMaxLength);
        builder.Property(e => e.Activa);

        builder.HasIndex(e => e.Abreviatura).IsUnique();
        builder.HasIndex(e => e.Rfc).IsUnique();
        builder.HasOne<RegimenFiscal>().WithMany().HasForeignKey(e => e.RegimenFiscal).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UsoCfdi>().WithMany().HasForeignKey(e => e.UsoCfdi).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RegimenCapital>().WithMany().HasForeignKey(e => e.RegimenCapitalId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditColumns();
    }
}
