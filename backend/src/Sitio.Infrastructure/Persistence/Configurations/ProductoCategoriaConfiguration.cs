using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Productos;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>DB-050: categorías del producto, una principal (índice único parcial + trigger diferido).</summary>
internal sealed class ProductoCategoriaConfiguration : IEntityTypeConfiguration<ProductoCategoria>
{
    public void Configure(EntityTypeBuilder<ProductoCategoria> builder)
    {
        builder.ToTable("producto_categoria");
        builder.HasKey(pc => new { pc.ProductoId, pc.CategoriaId });
        builder.HasIndex(pc => pc.ProductoId).IsUnique().HasFilter("es_principal").HasDatabaseName("ux_producto_categoria_principal");
        builder.HasIndex(pc => pc.CategoriaId);
        builder.HasOne<Producto>().WithMany().HasForeignKey(pc => pc.ProductoId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Categoria>().WithMany().HasForeignKey(pc => pc.CategoriaId).OnDelete(DeleteBehavior.Restrict);
    }
}
