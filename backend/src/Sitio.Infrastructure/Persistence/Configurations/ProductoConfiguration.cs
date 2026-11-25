using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Content;
using Sitio.Domain.Productos;
using Sitio.Domain.Sat;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>
/// DB-020/DB-021: producto. El SKU sale de la secuencia <c>sku_seq</c> y un trigger impide
/// cambiarlo; el nombre es único normalizado entre productos no inactivos
/// (<c>ux_producto_nombre_activo</c>, índice sobre expresión creado con SQL).
/// </summary>
internal sealed class ProductoConfiguration : IEntityTypeConfiguration<Producto>
{
    /// <summary>Default de la columna sku. La secuencia la crea la migración Producto.</summary>
    public const string SkuDefaultSql = "'P-' || lpad(nextval('sku_seq')::text, 6, '0')";

    public void Configure(EntityTypeBuilder<Producto> builder)
    {
        builder.ToTable("producto", table =>
        {
            table.HasCheckConstraint("ck_producto_sku", "sku ~ '^P-[0-9]{6}$'");
            table.HasCheckConstraint("ck_producto_barcode", "codigo_barras IS NULL OR codigo_barras ~ '^[0-9]{8,14}$'");
            table.HasCheckConstraint("ck_producto_nombre", SqlChecks.Required("nombre", 1, Producto.NombreMaxLength));
            table.HasCheckConstraint("ck_producto_slug", string.Create(
                CultureInfo.InvariantCulture,
                $"slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$' AND char_length(slug) <= {Producto.SlugMaxLength}"));
            table.HasCheckConstraint("ck_producto_estado", LowercaseEnumConverter<EstadoProducto>.CheckIn("estado"));
            table.HasCheckConstraint("ck_producto_descripcion_corta",
                SqlChecks.Optional("descripcion_corta", Producto.DescripcionCortaMaxLength));
            table.HasCheckConstraint("ck_producto_descripcion", SqlChecks.Optional("descripcion", Producto.DescripcionMaxLength));
            table.HasCheckConstraint("ck_producto_precio", "precio IS NULL OR precio > 0");
            table.HasCheckConstraint("ck_producto_objeto", "objeto_impuesto IS NULL OR objeto_impuesto IN ('01','02','03')");
            table.HasCheckConstraint("ck_producto_iva", "tasa_iva IS NULL OR tasa_iva IN (0,0.08,0.16)");
            // 01 = "No objeto de impuesto": no lleva tasa de IVA.
            table.HasCheckConstraint("ck_producto_iva_objeto", "objeto_impuesto IS DISTINCT FROM '01' OR tasa_iva IS NULL");
            table.HasCheckConstraint("ck_producto_clave_reservada",
                $"clave_prod_serv IS DISTINCT FROM '{Producto.ClaveProdServReservada}'");
            // DB-021 / RN-PR02: un publicado está completo. La categoría la exige DB-050 (tabla aparte).
            // tasa_iva puede ser NULL (= exento), así que no entra aquí.
            table.HasCheckConstraint("ck_producto_publicable",
                "estado <> 'publicado' OR (precio IS NOT NULL AND clave_prod_serv IS NOT NULL " +
                "AND unidad_medida_id IS NOT NULL AND objeto_impuesto IS NOT NULL)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Sku).HasMaxLength(Producto.SkuLength).IsRequired()
            .HasDefaultValueSql(SkuDefaultSql).ValueGeneratedOnAdd();
        builder.Property(x => x.Sku).Metadata.SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Throw);
        builder.Property(x => x.CodigoBarras).HasMaxLength(14);
        builder.Property(x => x.Nombre).HasMaxLength(Producto.NombreMaxLength).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(Producto.SlugMaxLength).IsRequired();
        builder.Property(x => x.Estado).HasConversion<LowercaseEnumConverter<EstadoProducto>>()
            .HasMaxLength(LowercaseEnumConverter<EstadoProducto>.ColumnLength).IsRequired();
        builder.Property(x => x.DescripcionCorta).HasMaxLength(Producto.DescripcionCortaMaxLength);
        builder.Property(x => x.Descripcion);
        builder.Property(x => x.Precio).HasPrecision(12, 2);
        builder.Property(x => x.ClaveProdServ).HasMaxLength(8);
        builder.Property(x => x.ObjetoImpuesto).HasMaxLength(2);
        builder.Property(x => x.TasaIva).HasPrecision(5, 4);
        builder.Property(x => x.VenderEnLinea).IsRequired();
        builder.Property(x => x.PublishedAt).HasColumnType("timestamptz");

        builder.HasIndex(x => x.Sku).IsUnique();
        builder.HasIndex(x => x.Slug).IsUnique();
        builder.HasIndex(x => x.CodigoBarras).IsUnique().HasFilter("codigo_barras IS NOT NULL");
        builder.HasOne<ClaveProdServ>().WithMany().HasForeignKey(x => x.ClaveProdServ).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnidadMedida>().WithMany().HasForeignKey(x => x.UnidadMedidaId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditColumns();
    }
}
