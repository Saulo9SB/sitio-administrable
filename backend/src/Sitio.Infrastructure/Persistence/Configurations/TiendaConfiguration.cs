using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Tienda;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>DB-026: configuración de la tienda, registro único (id = 1).</summary>
internal sealed class StoreSettingsConfiguration : IEntityTypeConfiguration<StoreSettings>
{
    public void Configure(EntityTypeBuilder<StoreSettings> builder)
    {
        builder.ToTable("store_settings", t =>
        {
            t.HasCheckConstraint("ck_store_settings_singleton", SqlChecks.Singleton());
            t.HasCheckConstraint("ck_store_settings_mensaje_cerrada",
                SqlChecks.Optional("mensaje_cerrada", StoreSettings.MensajeCerradaMaxLength));
            // Cerrada sin mensaje dejaría al cliente sin saber por qué (RF-K08).
            t.HasCheckConstraint("ck_store_settings_cerrada_con_mensaje", "tienda_abierta OR mensaje_cerrada IS NOT NULL");
            t.HasCheckConstraint("ck_store_settings_spei_banco", SqlChecks.Optional("spei_banco", StoreSettings.SpeiBancoMaxLength));
            t.HasCheckConstraint("ck_store_settings_spei_titular", SqlChecks.Optional("spei_titular", StoreSettings.SpeiTitularMaxLength));
            t.HasCheckConstraint("ck_store_settings_spei_clabe", "spei_clabe IS NULL OR spei_clabe ~ '^[0-9]{18}$'");
            t.HasCheckConstraint("ck_store_settings_spei_completo",
                "(spei_banco IS NULL) = (spei_titular IS NULL) AND (spei_titular IS NULL) = (spei_clabe IS NULL)");
            t.HasCheckConstraint("ck_store_settings_whatsapp_pedidos", string.Create(
                CultureInfo.InvariantCulture,
                $"whatsapp_pedidos IS NULL OR whatsapp_pedidos ~ '^[1-9][0-9]{{10,{StoreSettings.WhatsappMaxLength - 1}}}$'"));
            t.HasCheckConstraint("ck_store_settings_umbral", "umbral_pocas_existencias >= 0");
            t.HasCheckConstraint("ck_store_settings_limite_ip", "limite_pedidos_por_ip BETWEEN 1 AND 1000");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.TiendaAbierta);
        builder.Property(s => s.MensajeCerrada).HasMaxLength(StoreSettings.MensajeCerradaMaxLength);
        builder.Property(s => s.SpeiBanco).HasMaxLength(StoreSettings.SpeiBancoMaxLength);
        builder.Property(s => s.SpeiTitular).HasMaxLength(StoreSettings.SpeiTitularMaxLength);
        builder.Property(s => s.SpeiClabe).HasColumnType("char(18)");
        builder.Property(s => s.WhatsappPedidos).HasMaxLength(StoreSettings.WhatsappMaxLength);
        builder.Property(s => s.UmbralPocasExistencias).HasPrecision(12, 3);
        builder.ConfigureAuditColumns();
    }
}

/// <summary>DB-026: métodos de pago fijos con su vencimiento (RN-T06).</summary>
internal sealed class MetodoPagoConfiguration : IEntityTypeConfiguration<MetodoPago>
{
    public void Configure(EntityTypeBuilder<MetodoPago> builder)
    {
        var domicilio = SnakeCaseEnumConverter<ClaveMetodoPago>.ToDb(ClaveMetodoPago.EfectivoDomicilio);
        builder.ToTable("metodo_pago", t =>
        {
            t.HasCheckConstraint("ck_metodo_pago_clave", SnakeCaseEnumConverter<ClaveMetodoPago>.CheckIn("clave"));
            t.HasCheckConstraint("ck_metodo_pago_nombre", SqlChecks.Required("nombre", 1, MetodoPago.NombreMaxLength));
            // El efectivo a domicilio nunca vence solo (07 §4); los demás siempre tienen vencimiento.
            t.HasCheckConstraint("ck_metodo_pago_vencimiento", string.Create(
                CultureInfo.InvariantCulture,
                $"CASE WHEN clave = '{domicilio}' THEN vencimiento_minutos IS NULL " +
                $"ELSE coalesce(vencimiento_minutos BETWEEN {MetodoPago.VencimientoMinimoMinutos} AND {MetodoPago.VencimientoMaximoMinutos}, false) END"));
            t.HasCheckConstraint("ck_metodo_pago_orden", "orden >= 0");
        });

        builder.HasKey(m => m.Clave);
        builder.Property(m => m.Clave).HasConversion<SnakeCaseEnumConverter<ClaveMetodoPago>>()
            .HasMaxLength(SnakeCaseEnumConverter<ClaveMetodoPago>.ColumnLength).ValueGeneratedNever();
        builder.Property(m => m.Nombre).HasMaxLength(MetodoPago.NombreMaxLength).IsRequired();
        builder.ConfigureAuditColumns();
    }
}
