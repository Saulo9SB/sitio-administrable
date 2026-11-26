using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Clientes;
using Sitio.Domain.Empresas;
using Sitio.Domain.Sat;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>DB-028: tipo de venta. Contado → PUE; crédito → PPD con días de crédito.</summary>
internal sealed class TipoVentaConfiguration : IEntityTypeConfiguration<TipoVenta>
{
    public void Configure(EntityTypeBuilder<TipoVenta> builder)
    {
        builder.ToTable("tipo_venta", t =>
        {
            t.HasCheckConstraint("ck_tipo_venta_clave", string.Create(CultureInfo.InvariantCulture, $"clave ~ '^[A-Z0-9]{{1,{TipoVenta.ClaveMaxLength}}}$'"));
            t.HasCheckConstraint("ck_tipo_venta_nombre", SqlChecks.Required("nombre", 1, TipoVenta.NombreMaxLength));
            t.HasCheckConstraint("ck_tipo_venta_metodo", "(es_credito AND metodo_pago_sat = 'PPD') OR (NOT es_credito AND metodo_pago_sat = 'PUE')");
            t.HasCheckConstraint("ck_tipo_venta_dias", "dias_credito >= 0 AND (es_credito OR dias_credito = 0)");
            t.HasCheckConstraint("ck_tipo_venta_forma_pago", "forma_pago_sat IS NULL OR forma_pago_sat ~ '^[0-9]{2}$'");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Clave).HasMaxLength(TipoVenta.ClaveMaxLength).IsRequired();
        builder.Property(x => x.Nombre).HasMaxLength(TipoVenta.NombreMaxLength).IsRequired();
        builder.Property(x => x.MetodoPagoSat).HasColumnType("char(3)").IsRequired();
        builder.Property(x => x.FormaPagoSat).HasColumnType("char(2)");
        builder.HasIndex(x => x.Clave).IsUnique().HasDatabaseName("ux_tipo_venta_clave");
        builder.ConfigureAuditColumns();
    }
}

/// <summary>
/// DB-028: cliente (doc 05 §9). Lo que cruza tablas (régimen y uso del tipo de persona y entre sí;
/// teléfono único entre clientes y contactos) lo revisan triggers: ver <c>SqlFunctions.CreateReglasCliente</c>.
/// </summary>
internal sealed class ClienteConfiguration : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> builder)
    {
        var moral = LowercaseEnumConverter<TipoPersona>.DbValues[(int)TipoPersona.Moral];
        var fisica = LowercaseEnumConverter<TipoPersona>.DbValues[(int)TipoPersona.Fisica];

        builder.ToTable("cliente", t =>
        {
            t.HasCheckConstraint("ck_cliente_telefono", "telefono ~ '^[0-9]{10}$'");
            t.HasCheckConstraint("ck_cliente_nombre", SqlChecks.Required("nombre", 1, Cliente.NombreMaxLength));
            t.HasCheckConstraint("ck_cliente_tipo_persona", "tipo_persona IS NULL OR " + LowercaseEnumConverter<TipoPersona>.CheckIn("tipo_persona"));
            t.HasCheckConstraint("ck_cliente_cp", "codigo_postal IS NULL OR codigo_postal ~ '^[0-9]{5}$'");
            t.HasCheckConstraint("ck_cliente_rfc_formato", $"rfc IS NULL OR rfc ~ '{Empresa.RfcPattern}'");
            t.HasCheckConstraint("ck_cliente_razon_social", "razon_social IS NULL OR (razon_social = upper(razon_social) AND " +
                SqlChecks.Required("razon_social", 1, Cliente.RazonSocialMaxLength) + ")");
            t.HasCheckConstraint("ck_cliente_generico",
                $"NOT es_generico OR (rfc = '{Cliente.RfcGenerico}' AND razon_social = '{Cliente.RazonSocialGenerico}' " +
                $"AND regimen_fiscal = '{Cliente.RegimenGenerico}' AND uso_cfdi = '{Cliente.UsoGenerico}' AND tipo_persona IS NULL AND regimen_capital_id IS NULL)");
            t.HasCheckConstraint("ck_cliente_fiscal",
                "es_generico OR (tipo_persona IS NOT NULL AND rfc IS NOT NULL AND razon_social IS NOT NULL " +
                $"AND regimen_fiscal IS NOT NULL AND uso_cfdi IS NOT NULL AND codigo_postal IS NOT NULL AND rfc <> '{Cliente.RfcGenerico}')");
            t.HasCheckConstraint("ck_cliente_rfc_longitud", string.Create(CultureInfo.InvariantCulture,
                $"es_generico OR (tipo_persona = '{moral}' AND char_length(rfc) = {Empresa.RfcMoralLength}) OR (tipo_persona = '{fisica}' AND char_length(rfc) = {Empresa.RfcFisicaLength})"));
            t.HasCheckConstraint("ck_cliente_capital_solo_moral", $"tipo_persona = '{moral}' OR regimen_capital_id IS NULL");
            t.HasCheckConstraint("ck_cliente_pais", "pais ~ '^[A-Z]{3}$'");
            t.HasCheckConstraint("ck_cliente_calle", SqlChecks.Optional("calle", Cliente.CalleMaxLength));
            t.HasCheckConstraint("ck_cliente_no_exterior", SqlChecks.Optional("no_exterior", Cliente.NumeroMaxLength));
            t.HasCheckConstraint("ck_cliente_no_interior", SqlChecks.Optional("no_interior", Cliente.NumeroMaxLength));
            t.HasCheckConstraint("ck_cliente_colonia", SqlChecks.Optional("colonia", Cliente.ColoniaMaxLength));
            t.HasCheckConstraint("ck_cliente_ciudad", SqlChecks.Optional("ciudad", Cliente.CiudadMaxLength));
            t.HasCheckConstraint("ck_cliente_estado", SqlChecks.Optional("estado", Cliente.EstadoMaxLength));
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Telefono).HasColumnType("char(10)").IsRequired();
        builder.Property(c => c.Nombre).HasMaxLength(Cliente.NombreMaxLength).IsRequired();
        builder.Property(c => c.TipoPersona).HasConversion<LowercaseEnumConverter<TipoPersona>>()
            .HasMaxLength(LowercaseEnumConverter<TipoPersona>.ColumnLength);
        builder.Property(c => c.Rfc).HasMaxLength(Empresa.RfcFisicaLength);
        builder.Property(c => c.RazonSocial).HasMaxLength(Cliente.RazonSocialMaxLength);
        builder.Property(c => c.RegimenFiscal).HasMaxLength(3);
        builder.Property(c => c.UsoCfdi).HasMaxLength(4);
        builder.Property(c => c.Calle).HasMaxLength(Cliente.CalleMaxLength);
        builder.Property(c => c.NoExterior).HasMaxLength(Cliente.NumeroMaxLength);
        builder.Property(c => c.NoInterior).HasMaxLength(Cliente.NumeroMaxLength);
        builder.Property(c => c.Colonia).HasMaxLength(Cliente.ColoniaMaxLength);
        builder.Property(c => c.Ciudad).HasMaxLength(Cliente.CiudadMaxLength);
        builder.Property(c => c.Estado).HasMaxLength(Cliente.EstadoMaxLength);
        builder.Property(c => c.CodigoPostal).HasColumnType("char(5)");
        builder.Property(c => c.Pais).HasColumnType("char(3)").IsRequired();

        builder.HasOne<TipoVenta>().WithMany().HasForeignKey(c => c.TipoVentaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RegimenFiscal>().WithMany().HasForeignKey(c => c.RegimenFiscal).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UsoCfdi>().WithMany().HasForeignKey(c => c.UsoCfdi).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RegimenCapital>().WithMany().HasForeignKey(c => c.RegimenCapitalId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.Telefono).IsUnique().HasDatabaseName("ux_cliente_telefono");
        // RFC real único; el genérico (XAXX010101000) se repite.
        builder.HasIndex(c => c.Rfc).IsUnique().HasFilter("NOT es_generico").HasDatabaseName("ux_cliente_rfc");
        builder.ConfigureAuditColumns();
    }
}

internal sealed class ClienteContactoConfiguration : IEntityTypeConfiguration<ClienteContacto>
{
    public void Configure(EntityTypeBuilder<ClienteContacto> builder)
    {
        builder.ToTable("cliente_contacto", t =>
        {
            t.HasCheckConstraint("ck_contacto_nombre", SqlChecks.Required("nombre", 1, ClienteContacto.NombreMaxLength));
            t.HasCheckConstraint("ck_contacto_telefono", "telefono IS NULL OR telefono ~ '^[0-9]{10}$'");
            t.HasCheckConstraint("ck_contacto_correo", string.Create(CultureInfo.InvariantCulture,
                $"correo IS NULL OR (char_length(correo) <= {ClienteContacto.CorreoMaxLength} AND correo ~ '^[^@[:space:]]+@[^@[:space:]]+\\.[^@[:space:]]+$')"));
            t.HasCheckConstraint("ck_contacto_medio", "telefono IS NOT NULL OR correo IS NOT NULL");
            t.HasCheckConstraint("ck_contacto_facturas_correo", "NOT recibe_facturas OR correo IS NOT NULL");
            t.HasCheckConstraint("ck_contacto_estado", LowercaseEnumConverter<EstadoContacto>.CheckIn("estado"));
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Nombre).HasMaxLength(ClienteContacto.NombreMaxLength).IsRequired();
        builder.Property(c => c.Telefono).HasColumnType("char(10)");
        builder.Property(c => c.Correo).HasMaxLength(ClienteContacto.CorreoMaxLength);
        builder.Property(c => c.Estado).HasConversion<LowercaseEnumConverter<EstadoContacto>>()
            .HasMaxLength(LowercaseEnumConverter<EstadoContacto>.ColumnLength).IsRequired();
        builder.HasOne<Cliente>().WithMany().HasForeignKey(c => c.ClienteId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => c.Telefono).IsUnique().HasFilter("activo AND telefono IS NOT NULL").HasDatabaseName("ux_contacto_telefono");
        builder.HasIndex(c => c.ClienteId, "ix_cliente_contacto_cliente_id").HasDatabaseName("ix_cliente_contacto_cliente_id");
        builder.HasIndex(c => c.ClienteId, "ux_contacto_principal").IsUnique().HasFilter("es_principal").HasDatabaseName("ux_contacto_principal");
        builder.ConfigureAuditColumns();
    }
}
