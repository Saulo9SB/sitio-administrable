using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Sat;

namespace Sitio.Infrastructure.Persistence.Configurations;

internal sealed class RegimenFiscalConfiguration : IEntityTypeConfiguration<RegimenFiscal>
{
    public void Configure(EntityTypeBuilder<RegimenFiscal> builder)
    {
        builder.ToTable("sat_regimen_fiscal");
        builder.HasKey(r => r.Clave);
        builder.Property(r => r.Clave).HasMaxLength(3);
        builder.Property(r => r.Descripcion).HasMaxLength(200).IsRequired();
    }
}

internal sealed class UsoCfdiConfiguration : IEntityTypeConfiguration<UsoCfdi>
{
    public void Configure(EntityTypeBuilder<UsoCfdi> builder)
    {
        builder.ToTable("sat_uso_cfdi");
        builder.HasKey(u => u.Clave);
        builder.Property(u => u.Clave).HasMaxLength(4);
        builder.Property(u => u.Descripcion).HasMaxLength(200).IsRequired();
    }
}

internal sealed class RegimenFiscalUsoCfdiConfiguration : IEntityTypeConfiguration<RegimenFiscalUsoCfdi>
{
    public void Configure(EntityTypeBuilder<RegimenFiscalUsoCfdi> builder)
    {
        builder.ToTable("sat_regimen_fiscal_uso_cfdi");
        builder.HasKey(x => new { x.RegimenFiscalClave, x.UsoCfdiClave });
        builder.Property(x => x.RegimenFiscalClave).HasMaxLength(3);
        builder.Property(x => x.UsoCfdiClave).HasMaxLength(4);
        builder.HasOne<RegimenFiscal>().WithMany().HasForeignKey(x => x.RegimenFiscalClave).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UsoCfdi>().WithMany().HasForeignKey(x => x.UsoCfdiClave).OnDelete(DeleteBehavior.Cascade);
        // Consulta típica: usos permitidos para un régimen → la PK (regimen, uso) ya la cubre.
    }
}

internal sealed class ClaveProdServConfiguration : IEntityTypeConfiguration<ClaveProdServ>
{
    public void Configure(EntityTypeBuilder<ClaveProdServ> builder)
    {
        builder.ToTable("sat_clave_prod_serv", t =>
        {
            t.HasCheckConstraint("ck_sat_clave_prod_serv_clave", "clave ~ '^[0-9]{8}$'");
            t.HasCheckConstraint("ck_sat_clave_prod_serv_descripcion", "btrim(descripcion) <> '' AND char_length(descripcion) <= 1000");
        });
        builder.HasKey(x => x.Clave);
        builder.Property(x => x.Clave).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Descripcion).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Activa).HasDefaultValue(true);
    }
}

internal sealed class ClaveUnidadConfiguration : IEntityTypeConfiguration<ClaveUnidad>
{
    public void Configure(EntityTypeBuilder<ClaveUnidad> builder)
    {
        builder.ToTable("sat_clave_unidad", t =>
        {
            t.HasCheckConstraint("ck_sat_clave_unidad_clave", "clave = btrim(clave) AND char_length(clave) BETWEEN 1 AND 3");
            t.HasCheckConstraint("ck_sat_clave_unidad_nombre", "btrim(nombre) <> '' AND char_length(nombre) <= 100");
            t.HasCheckConstraint("ck_sat_clave_unidad_simbolo", "simbolo IS NULL OR (btrim(simbolo) <> '' AND char_length(simbolo) <= 20)");
        });
        builder.HasKey(x => x.Clave);
        builder.Property(x => x.Clave).HasMaxLength(3).IsRequired();
        builder.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Simbolo).HasMaxLength(20);
        builder.Property(x => x.Activa).HasDefaultValue(true);
    }
}
