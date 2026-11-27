using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Empresas;
using Sitio.Domain.Productos;
using Sitio.Domain.Tienda;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>DB-030: líneas del pedido (copias inmutables) y de qué almacén sale cada una.</summary>
internal sealed class LineaPedidoConfiguration : IEntityTypeConfiguration<LineaPedido>
{
    public void Configure(EntityTypeBuilder<LineaPedido> builder)
    {
        builder.ToTable("linea_pedido", t =>
        {
            t.HasCheckConstraint("ck_linea_pedido_nombre", SqlChecks.Required("nombre", 1, LineaPedido.NombreMaxLength));
            t.HasCheckConstraint("ck_linea_pedido_cantidad", "cantidad > 0");
            t.HasCheckConstraint("ck_linea_pedido_precio", "precio_unitario >= 0");
            t.HasCheckConstraint("ck_linea_pedido_subtotal", "subtotal = round(precio_unitario * cantidad, 2)");
        });
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Nombre).HasMaxLength(LineaPedido.NombreMaxLength).IsRequired();
        builder.Property(l => l.Sku).HasMaxLength(20).IsRequired();
        builder.Property(l => l.Unidad).HasMaxLength(10).IsRequired();
        builder.Property(l => l.ClaveProdServ).HasMaxLength(8);
        builder.Property(l => l.PrecioUnitario).HasPrecision(12, 2);
        builder.Property(l => l.Cantidad).HasPrecision(12, 3);
        builder.Property(l => l.Subtotal).HasPrecision(12, 2);
        builder.HasOne<Pedido>().WithMany().HasForeignKey(l => l.PedidoId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Producto>().WithMany().HasForeignKey(l => l.ProductoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(l => new { l.PedidoId, l.ProductoId }).IsUnique().HasDatabaseName("ux_linea_pedido_producto");
    }
}

internal sealed class LineaSuministroConfiguration : IEntityTypeConfiguration<LineaSuministro>
{
    public void Configure(EntityTypeBuilder<LineaSuministro> builder)
    {
        builder.ToTable("linea_suministro", t => t.HasCheckConstraint("ck_linea_suministro_cantidad", "cantidad > 0"));
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Cantidad).HasPrecision(12, 3);
        builder.HasOne<LineaPedido>().WithMany().HasForeignKey(s => s.LineaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Almacen>().WithMany().HasForeignKey(s => s.AlmacenId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => new { s.LineaId, s.AlmacenId }).IsUnique().HasDatabaseName("ux_linea_suministro_almacen");
    }
}

/// <summary>DB-031: pagos y reembolsos. El id del proveedor es único cuando existe (RN-C10).</summary>
internal sealed class PagoConfiguration : IEntityTypeConfiguration<Pago>
{
    public void Configure(EntityTypeBuilder<Pago> builder)
    {
        var mp = SnakeCaseEnumConverter<ProveedorPago>.ToDb(ProveedorPago.MercadoPago);
        builder.ToTable("pago", t =>
        {
            t.HasCheckConstraint("ck_pago_metodo", SnakeCaseEnumConverter<ClaveMetodoPago>.CheckIn("metodo"));
            t.HasCheckConstraint("ck_pago_proveedor", SnakeCaseEnumConverter<ProveedorPago>.CheckIn("proveedor"));
            t.HasCheckConstraint("ck_pago_estado", SnakeCaseEnumConverter<EstadoMovimientoPago>.CheckIn("estado"));
            t.HasCheckConstraint("ck_pago_monto", "monto > 0");
            t.HasCheckConstraint("ck_pago_mercado_pago_id", $"proveedor <> '{mp}' OR proveedor_pago_id IS NOT NULL");
            t.HasCheckConstraint("ck_pago_referencia", SqlChecks.Optional("referencia", Pago.ReferenciaMaxLength));
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Metodo).HasConversion<SnakeCaseEnumConverter<ClaveMetodoPago>>()
            .HasMaxLength(SnakeCaseEnumConverter<ClaveMetodoPago>.ColumnLength).IsRequired();
        builder.Property(p => p.Proveedor).HasConversion<SnakeCaseEnumConverter<ProveedorPago>>()
            .HasMaxLength(SnakeCaseEnumConverter<ProveedorPago>.ColumnLength).IsRequired();
        builder.Property(p => p.Estado).HasConversion<SnakeCaseEnumConverter<EstadoMovimientoPago>>()
            .HasMaxLength(SnakeCaseEnumConverter<EstadoMovimientoPago>.ColumnLength).IsRequired();
        builder.Property(p => p.ProveedorPagoId).HasMaxLength(Pago.ProveedorIdMaxLength);
        builder.Property(p => p.Monto).HasPrecision(12, 2);
        builder.Property(p => p.Referencia).HasMaxLength(Pago.ReferenciaMaxLength);
        builder.Property(p => p.Raw).HasColumnType("jsonb");
        builder.Property(p => p.Usuario).HasMaxLength(100).IsRequired();
        builder.Property(p => p.CreatedAt).HasColumnType("timestamptz").HasDefaultValueSql("now()");
        builder.HasOne<Pedido>().WithMany().HasForeignKey(p => p.PedidoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.ProveedorPagoId).IsUnique().HasFilter("proveedor_pago_id IS NOT NULL")
            .HasDatabaseName("ux_pago_proveedor_pago_id");
    }
}

internal sealed class ReembolsoConfiguration : IEntityTypeConfiguration<Reembolso>
{
    public void Configure(EntityTypeBuilder<Reembolso> builder)
    {
        builder.ToTable("reembolso", t =>
        {
            t.HasCheckConstraint("ck_reembolso_monto", "monto > 0");
            t.HasCheckConstraint("ck_reembolso_motivo", SqlChecks.Required("motivo", 1, Reembolso.MotivoMaxLength));
        });
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Monto).HasPrecision(12, 2);
        builder.Property(r => r.Motivo).HasMaxLength(Reembolso.MotivoMaxLength).IsRequired();
        builder.Property(r => r.ProveedorReembolsoId).HasMaxLength(Pago.ProveedorIdMaxLength);
        builder.Property(r => r.Usuario).HasMaxLength(100).IsRequired();
        builder.Property(r => r.CreatedAt).HasColumnType("timestamptz").HasDefaultValueSql("now()");
        builder.HasOne<Pago>().WithMany().HasForeignKey(r => r.PagoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => r.ProveedorReembolsoId).IsUnique().HasFilter("proveedor_reembolso_id IS NOT NULL")
            .HasDatabaseName("ux_reembolso_proveedor_id");
    }
}

/// <summary>
/// DB-032: historial del pedido. Los estados los escribe el trigger <c>tg_pedido_historial</c>; el
/// cambio de cliente (API-065) lo registra la API con los nombres.
/// </summary>
internal sealed class HistorialPedidoConfiguration : IEntityTypeConfiguration<HistorialPedido>
{
    public void Configure(EntityTypeBuilder<HistorialPedido> builder)
    {
        builder.ToTable("historial_pedido", t => t.HasCheckConstraint("ck_historial_pedido_campo",
            $"campo IN ('estado_pago', 'estado_entrega', '{HistorialPedido.CampoCliente}')"));
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).UseIdentityAlwaysColumn();
        builder.Property(h => h.Campo).HasMaxLength(20).IsRequired();
        builder.Property(h => h.ValorAnterior).HasMaxLength(HistorialPedido.ValorMaxLength);
        builder.Property(h => h.ValorNuevo).HasMaxLength(HistorialPedido.ValorMaxLength).IsRequired();
        builder.Property(h => h.Motivo).HasMaxLength(200);
        builder.Property(h => h.Usuario).HasMaxLength(100).IsRequired();
        builder.Property(h => h.OcurridoAt).HasColumnType("timestamptz").HasDefaultValueSql("now()");
        builder.HasOne<Pedido>().WithMany().HasForeignKey(h => h.PedidoId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(h => new { h.PedidoId, h.OcurridoAt }).HasDatabaseName("ix_historial_pedido_pedido");
    }
}
