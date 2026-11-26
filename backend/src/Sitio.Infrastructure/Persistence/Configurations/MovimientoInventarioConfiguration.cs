using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Empresas;
using Sitio.Domain.Productos;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>
/// DB-024: movimientos de inventario, append-only. El trigger <c>tg_movimiento_solo_agregar</c>
/// rechaza UPDATE/DELETE/TRUNCATE y <c>tg_movimiento_almacen_sucursal</c> exige que el almacén sea
/// de la sucursal indicada.
/// </summary>
internal sealed class MovimientoInventarioConfiguration : IEntityTypeConfiguration<MovimientoInventario>
{
    public void Configure(EntityTypeBuilder<MovimientoInventario> builder)
    {
        var ajuste = LowercaseEnumConverter<TipoMovimiento>.DbValues[(int)TipoMovimiento.Ajuste];
        builder.ToTable("movimiento_inventario", t =>
        {
            t.HasCheckConstraint("ck_movimiento_inventario_tipo", LowercaseEnumConverter<TipoMovimiento>.CheckIn("tipo"));
            // Solo un ajuste puede restar; ningún movimiento es cero.
            t.HasCheckConstraint("ck_movimiento_inventario_cantidad", $"cantidad <> 0 AND (tipo = '{ajuste}' OR cantidad > 0)");
            t.HasCheckConstraint("ck_movimiento_inventario_motivo", SqlChecks.Optional("motivo", MovimientoInventario.MotivoMaxLength));
            t.HasCheckConstraint("ck_movimiento_inventario_ajuste_con_motivo", $"tipo <> '{ajuste}' OR motivo IS NOT NULL");
            t.HasCheckConstraint("ck_movimiento_inventario_usuario", SqlChecks.Required("usuario", 1, MovimientoInventario.UsuarioMaxLength));
        });

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).UseIdentityAlwaysColumn();
        builder.Property(m => m.Tipo).HasConversion<LowercaseEnumConverter<TipoMovimiento>>()
            .HasMaxLength(LowercaseEnumConverter<TipoMovimiento>.ColumnLength).IsRequired();
        builder.Property(m => m.Cantidad).HasPrecision(12, 3);
        builder.Property(m => m.Motivo).HasMaxLength(MovimientoInventario.MotivoMaxLength);
        builder.Property(m => m.Usuario).HasMaxLength(MovimientoInventario.UsuarioMaxLength).IsRequired();
        builder.Property(m => m.OcurridoAt).HasColumnType("timestamptz").HasDefaultValueSql("now()");

        // Kardex de un producto en un almacén, del más reciente al más antiguo.
        builder.HasIndex(m => new { m.ProductoId, m.AlmacenId, m.OcurridoAt }).IsDescending(false, false, true);
        builder.HasIndex(m => m.PedidoId).HasFilter("pedido_id IS NOT NULL");
        builder.HasOne<Sucursal>().WithMany().HasForeignKey(m => m.SucursalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Almacen>().WithMany().HasForeignKey(m => m.AlmacenId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Producto>().WithMany().HasForeignKey(m => m.ProductoId).OnDelete(DeleteBehavior.Restrict);
    }
}
