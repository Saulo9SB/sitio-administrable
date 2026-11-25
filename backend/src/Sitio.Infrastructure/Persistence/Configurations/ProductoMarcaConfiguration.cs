using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Productos;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>DB-051: marcas del producto; la de menor orden es la de la tarjeta.</summary>
internal sealed class ProductoMarcaConfiguration : IEntityTypeConfiguration<ProductoMarca>
{
    public void Configure(EntityTypeBuilder<ProductoMarca> builder)
    {
        builder.ToTable("producto_marca", t => t.HasCheckConstraint("ck_producto_marca_orden", SqlChecks.Positive("orden")));
        builder.HasKey(pm => new { pm.ProductoId, pm.MarcaId });
        builder.HasIndex(pm => pm.MarcaId);
        builder.HasOne<Producto>().WithMany().HasForeignKey(pm => pm.ProductoId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Marca>().WithMany().HasForeignKey(pm => pm.MarcaId).OnDelete(DeleteBehavior.Restrict);
    }
}
