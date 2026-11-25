using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Empresas;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>
/// DB-011: régimen capital. La abreviatura es única normalizada ("S.A. de C.V." = "s.a. de c.v."),
/// con el índice <c>ux_regimen_capital_abreviatura</c> creado con SQL en la migración.
/// </summary>
internal sealed class RegimenCapitalConfiguration : IEntityTypeConfiguration<RegimenCapital>
{
    public void Configure(EntityTypeBuilder<RegimenCapital> builder)
    {
        builder.ToTable("regimen_capital", t =>
        {
            t.HasCheckConstraint("ck_regimen_capital_abreviatura",
                SqlChecks.Required("abreviatura", 1, RegimenCapital.AbreviaturaMaxLength));
            t.HasCheckConstraint("ck_regimen_capital_descripcion",
                SqlChecks.Required("descripcion", 1, RegimenCapital.DescripcionMaxLength));
            t.HasCheckConstraint("ck_regimen_capital_orden", "orden >= 0");
        });

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Abreviatura).HasMaxLength(RegimenCapital.AbreviaturaMaxLength).IsRequired();
        builder.Property(r => r.Descripcion).HasMaxLength(RegimenCapital.DescripcionMaxLength).IsRequired();
        // Sin default en la BD: con "true" por defecto EF Core no distinguiría "false" de "sin asignar".
        builder.Property(r => r.Activo);
        builder.ConfigureAuditColumns();
    }
}
