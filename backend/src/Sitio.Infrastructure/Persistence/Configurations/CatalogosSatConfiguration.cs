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
