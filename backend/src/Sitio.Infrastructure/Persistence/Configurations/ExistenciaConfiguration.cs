using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Empresas;
using Sitio.Domain.Productos;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>
/// DB-023: existencias por producto y almacén (D-42). <c>disponible</c> no es columna (las
/// columnas generadas piden PostgreSQL 12 y el local es 11): lo calculan el dominio y la vista
/// <c>v_existencia</c>.
/// </summary>
internal sealed class ExistenciaConfiguration : IEntityTypeConfiguration<Existencia>
{
    public void Configure(EntityTypeBuilder<Existencia> builder)
    {
        builder.ToTable("existencia", t =>
        {
            t.HasCheckConstraint("ck_existencia_stock", "stock >= 0");
            t.HasCheckConstraint("ck_existencia_reservado", "reservado >= 0");
            t.HasCheckConstraint("ck_existencia_reservado_stock", "reservado <= stock");
            t.HasCheckConstraint("ck_existencia_minimo", "minimo >= 0");
        });

        builder.HasKey(e => new { e.ProductoId, e.AlmacenId });
        builder.Property(e => e.Stock).HasPrecision(12, 3).HasDefaultValue(0m);
        builder.Property(e => e.Reservado).HasPrecision(12, 3).HasDefaultValue(0m);
        builder.Property(e => e.Minimo).HasPrecision(12, 3).HasDefaultValue(0m);
        builder.Ignore(e => e.Disponible);
        builder.HasIndex(e => e.AlmacenId);
        builder.HasOne<Producto>().WithMany().HasForeignKey(e => e.ProductoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Almacen>().WithMany().HasForeignKey(e => e.AlmacenId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditColumns();
    }
}
