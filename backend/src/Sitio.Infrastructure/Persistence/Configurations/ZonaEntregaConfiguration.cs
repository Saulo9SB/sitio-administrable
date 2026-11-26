using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Empresas;
using Sitio.Domain.Tienda;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>DB-027: zonas de entrega por sucursal y los CP (o colonias) que cubren.</summary>
internal sealed class ZonaEntregaConfiguration : IEntityTypeConfiguration<ZonaEntrega>
{
    public void Configure(EntityTypeBuilder<ZonaEntrega> builder)
    {
        builder.ToTable("zona_entrega", t =>
        {
            t.HasCheckConstraint("ck_zona_entrega_nombre", SqlChecks.Required("nombre", 1, ZonaEntrega.NombreMaxLength));
            t.HasCheckConstraint("ck_zona_entrega_costo", "costo >= 0");
            t.HasCheckConstraint("ck_zona_entrega_minimo", "minimo_compra >= 0");
        });
        builder.HasKey(z => z.Id);
        builder.Property(z => z.Id).ValueGeneratedNever();
        builder.Property(z => z.Nombre).HasMaxLength(ZonaEntrega.NombreMaxLength).IsRequired();
        builder.Property(z => z.Costo).HasPrecision(12, 2);
        builder.Property(z => z.MinimoCompra).HasPrecision(12, 2);
        builder.HasOne<Sucursal>().WithMany().HasForeignKey(z => z.SucursalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(z => new { z.SucursalId, z.Nombre }).IsUnique().HasDatabaseName("ux_zona_entrega_nombre");
        builder.ConfigureAuditColumns();
    }
}

internal sealed class ZonaEntregaCpConfiguration : IEntityTypeConfiguration<ZonaEntregaCp>
{
    public void Configure(EntityTypeBuilder<ZonaEntregaCp> builder)
    {
        builder.ToTable("zona_entrega_cp", t =>
        {
            t.HasCheckConstraint("ck_zona_entrega_cp_formato", "cp ~ '^[0-9]{5}$'");
            t.HasCheckConstraint("ck_zona_entrega_cp_colonia", SqlChecks.Optional("colonia", ZonaEntregaCp.ColoniaMaxLength));
        });
        builder.HasKey(z => z.Id);
        builder.Property(z => z.Id).ValueGeneratedNever();
        builder.Property(z => z.Cp).HasColumnType("char(5)").IsRequired();
        builder.Property(z => z.Colonia).HasMaxLength(ZonaEntregaCp.ColoniaMaxLength);
        builder.HasOne<ZonaEntrega>().WithMany().HasForeignKey(z => z.ZonaId).OnDelete(DeleteBehavior.Cascade);
        // Búsqueda en el checkout: ¿qué zona cubre este CP? La unicidad (zona, cp, colonia) va en SQL
        // (coalesce de la colonia), ver SqlFunctions.CreateZonaCpUnica.
        builder.HasIndex(z => z.Cp).HasDatabaseName("ix_zona_entrega_cp_cp");
    }
}
