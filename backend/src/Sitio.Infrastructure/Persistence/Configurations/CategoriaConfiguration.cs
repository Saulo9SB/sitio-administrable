using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Productos;
using Sitio.Domain.Sat;

namespace Sitio.Infrastructure.Persistence.Configurations;

internal sealed class CategoriaConfiguration : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> builder)
    {
        builder.ToTable("categoria", table =>
        {
            table.HasCheckConstraint("ck_categoria_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 80");
            table.HasCheckConstraint("ck_categoria_slug", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$' AND char_length(slug) <= 80");
            table.HasCheckConstraint("ck_categoria_orden", "orden >= 0");
            table.HasCheckConstraint("ck_categoria_objeto", "objeto_impuesto_sugerido IS NULL OR objeto_impuesto_sugerido IN ('01','02','03')");
            table.HasCheckConstraint("ck_categoria_iva", "tasa_iva_sugerida IS NULL OR tasa_iva_sugerida IN (0,0.08,0.16)");
            // El menú público (D-53) solo enlaza categorías activas.
            table.HasCheckConstraint("ck_categoria_menu_activa", "activa OR NOT mostrar_en_menu");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Nombre).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Orden);
        builder.Property(x => x.Activa);
        builder.Property(x => x.MostrarEnMenu);
        builder.Property(x => x.ClaveProdServSugerida).HasMaxLength(8);
        builder.Property(x => x.ObjetoImpuestoSugerido).HasMaxLength(2);
        builder.Property(x => x.TasaIvaSugerida).HasPrecision(5, 4);

        // Nombre único normalizado entre activas (ux_categoria_nombre_activa, D-55): índice sobre
        // normalizar_nombre(nombre) creado con SQL en la migración CategoriaNombreNormalizado.
        builder.HasIndex(x => x.Slug).IsUnique();
        builder.HasIndex(x => x.UnidadMedidaSugeridaId);
        builder.HasOne<UnidadMedida>().WithMany().HasForeignKey(x => x.UnidadMedidaSugeridaId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<ClaveProdServ>().WithMany().HasForeignKey(x => x.ClaveProdServSugerida).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditColumns();
    }
}
