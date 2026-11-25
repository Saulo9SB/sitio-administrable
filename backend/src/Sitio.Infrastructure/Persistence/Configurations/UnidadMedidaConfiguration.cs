using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Productos;
using Sitio.Domain.Sat;

namespace Sitio.Infrastructure.Persistence.Configurations;

internal sealed class UnidadMedidaConfiguration : IEntityTypeConfiguration<UnidadMedida>
{
    public void Configure(EntityTypeBuilder<UnidadMedida> builder)
    {
        builder.ToTable("unidad_medida", table =>
        {
            table.HasCheckConstraint("ck_unidad_medida_clave", "clave = upper(btrim(clave)) AND char_length(clave) BETWEEN 1 AND 10");
            table.HasCheckConstraint("ck_unidad_medida_nombre", "nombre = btrim(nombre) AND char_length(nombre) BETWEEN 1 AND 50");
            table.HasCheckConstraint("ck_unidad_medida_abreviatura", "abreviatura = btrim(abreviatura) AND char_length(abreviatura) BETWEEN 1 AND 10");
            table.HasCheckConstraint("ck_unidad_medida_plural", "nombre_plural IS NULL OR (nombre_plural = btrim(nombre_plural) AND char_length(nombre_plural) <= 50)");
            table.HasCheckConstraint("ck_unidad_medida_decimales", "decimales BETWEEN 0 AND 3");
            table.HasCheckConstraint("ck_unidad_medida_enteros", "acepta_decimales OR decimales = 0");
            table.HasCheckConstraint("ck_unidad_medida_cantidades", "cantidad_minima > 0 AND incremento > 0");
            table.HasCheckConstraint("ck_unidad_medida_incremento_precision", "(NOT acepta_decimales AND cantidad_minima = trunc(cantidad_minima) AND incremento = trunc(incremento)) OR acepta_decimales");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.HasIndex(x => x.Clave).IsUnique();
        builder.HasIndex(x => x.Nombre).IsUnique();
        builder.Property(x => x.Clave).HasMaxLength(10).IsRequired();
        builder.Property(x => x.Nombre).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Abreviatura).HasMaxLength(10).IsRequired();
        builder.Property(x => x.NombrePlural).HasMaxLength(50);
        builder.Property(x => x.ClaveUnidadSat).HasMaxLength(3).IsRequired();
        builder.HasOne<ClaveUnidad>().WithMany().HasForeignKey(x => x.ClaveUnidadSat).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.AceptaDecimales);
        builder.Property(x => x.Decimales).HasColumnType("smallint");
        builder.Property(x => x.CantidadMinima).HasPrecision(12, 3);
        builder.Property(x => x.Incremento).HasPrecision(12, 3);
        builder.ConfigureAuditColumns();
    }
}
