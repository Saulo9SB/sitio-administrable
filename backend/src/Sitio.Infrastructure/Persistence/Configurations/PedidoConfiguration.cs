using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Clientes;
using Sitio.Domain.Empresas;
using Sitio.Domain.Tienda;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>
/// DB-029: pedido. Folio de una secuencia, token aleatorio (24 bytes de <c>gen_random_bytes</c> en
/// base64 apta para URL = 32 caracteres) y los dos estados de D-21 con CHECK.
/// </summary>
internal sealed class PedidoConfiguration : IEntityTypeConfiguration<Pedido>
{
    public const string FolioSecuencia = "pedido_folio_seq";

    /// <summary>Token por omisión: 32 caracteres [A-Za-z0-9_-].</summary>
    public const string TokenDefaultSql = "translate(encode(gen_random_bytes(24), 'base64'), '+/', '-_')";

    public void Configure(EntityTypeBuilder<Pedido> builder)
    {
        var domicilio = SnakeCaseEnumConverter<TipoEntrega>.ToDb(TipoEntrega.Domicilio);
        var efectivoDomicilio = SnakeCaseEnumConverter<ClaveMetodoPago>.ToDb(ClaveMetodoPago.EfectivoDomicilio);
        builder.ToTable("pedido", t =>
        {
            t.HasCheckConstraint("ck_pedido_token", string.Create(CultureInfo.InvariantCulture,
                $"char_length(token) >= {Pedido.TokenMinLength} AND token ~ '^[A-Za-z0-9_-]+$'"));
            t.HasCheckConstraint("ck_pedido_estado_pago", SnakeCaseEnumConverter<EstadoPago>.CheckIn("estado_pago"));
            t.HasCheckConstraint("ck_pedido_estado_entrega", SnakeCaseEnumConverter<EstadoEntrega>.CheckIn("estado_entrega"));
            t.HasCheckConstraint("ck_pedido_tipo_entrega", SnakeCaseEnumConverter<TipoEntrega>.CheckIn("tipo_entrega"));
            t.HasCheckConstraint("ck_pedido_metodo_pago", SnakeCaseEnumConverter<ClaveMetodoPago>.CheckIn("metodo_pago"));
            t.HasCheckConstraint("ck_pedido_nombre", SqlChecks.Required("cliente_nombre", 1, Pedido.NombreMaxLength));
            t.HasCheckConstraint("ck_pedido_telefono", "cliente_telefono ~ '^[0-9]{10}$'");
            t.HasCheckConstraint("ck_pedido_correo", SqlChecks.Optional("cliente_correo", Pedido.CorreoMaxLength));
            t.HasCheckConstraint("ck_pedido_notas", SqlChecks.Optional("notas", Pedido.NotasMaxLength));
            t.HasCheckConstraint("ck_pedido_domicilio",
                $"tipo_entrega <> '{domicilio}' OR (zona_entrega_id IS NOT NULL AND direccion_entrega IS NOT NULL)");
            t.HasCheckConstraint("ck_pedido_efectivo_domicilio", $"metodo_pago <> '{efectivoDomicilio}' OR tipo_entrega = '{domicilio}'");
            t.HasCheckConstraint("ck_pedido_factura", "NOT requiere_factura OR datos_factura IS NOT NULL");
            t.HasCheckConstraint("ck_pedido_importes", "subtotal >= 0 AND envio >= 0 AND total = subtotal + envio");
            t.HasCheckConstraint("ck_pedido_pagado", "(estado_pago IN ('pagado', 'pagado_tras_vencimiento', 'reembolsado')) = (paid_at IS NOT NULL)");
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Folio).HasDefaultValueSql($"nextval('{FolioSecuencia}')").ValueGeneratedOnAdd();
        builder.Ignore(p => p.FolioTexto);
        builder.Ignore(p => p.ReembolsoPendiente);
        builder.Property(p => p.Token).HasMaxLength(Pedido.TokenMaxLength).HasDefaultValueSql(TokenDefaultSql).ValueGeneratedOnAdd();
        builder.Property(p => p.ClienteNombre).HasMaxLength(Pedido.NombreMaxLength).IsRequired();
        builder.Property(p => p.ClienteTelefono).HasColumnType("char(10)").IsRequired();
        builder.Property(p => p.ClienteCorreo).HasMaxLength(Pedido.CorreoMaxLength);
        builder.Property(p => p.Notas).HasMaxLength(Pedido.NotasMaxLength);
        builder.Property(p => p.TipoEntrega).HasConversion<SnakeCaseEnumConverter<TipoEntrega>>()
            .HasMaxLength(SnakeCaseEnumConverter<TipoEntrega>.ColumnLength).IsRequired();
        builder.Property(p => p.MetodoPago).HasConversion<SnakeCaseEnumConverter<ClaveMetodoPago>>()
            .HasMaxLength(SnakeCaseEnumConverter<ClaveMetodoPago>.ColumnLength).IsRequired();
        builder.Property(p => p.EstadoPago).HasConversion<SnakeCaseEnumConverter<EstadoPago>>()
            .HasMaxLength(SnakeCaseEnumConverter<EstadoPago>.ColumnLength).IsRequired()
            .HasDefaultValueSql("'pendiente'");
        builder.Property(p => p.EstadoEntrega).HasConversion<SnakeCaseEnumConverter<EstadoEntrega>>()
            .HasMaxLength(SnakeCaseEnumConverter<EstadoEntrega>.ColumnLength).IsRequired()
            .HasDefaultValueSql("'nuevo'");
        builder.Property(p => p.DireccionEntrega).HasColumnType("jsonb");
        builder.Property(p => p.DatosFactura).HasColumnType("jsonb");
        builder.Property(p => p.Subtotal).HasPrecision(12, 2);
        builder.Property(p => p.Envio).HasPrecision(12, 2);
        builder.Property(p => p.Total).HasPrecision(12, 2);
        builder.Property(p => p.ExpiresAt).HasColumnType("timestamptz");
        builder.Property(p => p.PaidAt).HasColumnType("timestamptz");

        builder.HasOne<Sucursal>().WithMany().HasForeignKey(p => p.SucursalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cliente>().WithMany().HasForeignKey(p => p.ClienteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ZonaEntrega>().WithMany().HasForeignKey(p => p.ZonaEntregaId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.Folio).IsUnique().HasDatabaseName("ux_pedido_folio");
        builder.HasIndex(p => p.Token).IsUnique().HasDatabaseName("ux_pedido_token");
        // Vencimiento automático (DB-044): solo los pendientes con fecha.
        builder.HasIndex(p => p.ExpiresAt).HasFilter("estado_pago = 'pendiente' AND expires_at IS NOT NULL")
            .HasDatabaseName("ix_pedido_vencimiento");
        // DB-046: listas del admin (por sucursal y fecha, por estado de entrega) y búsqueda por teléfono.
        builder.HasIndex(p => new { p.SucursalId, p.CreatedAt }).IsDescending(false, true).HasDatabaseName("ix_pedido_sucursal_fecha");
        builder.HasIndex(p => new { p.SucursalId, p.EstadoEntrega, p.CreatedAt }).HasDatabaseName("ix_pedido_sucursal_entrega");
        builder.HasIndex(p => p.ClienteTelefono).HasDatabaseName("ix_pedido_telefono");
        builder.ConfigureAuditColumns();
    }
}
