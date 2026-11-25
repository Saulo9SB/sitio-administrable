using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Empresas;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>DB-014/DB-015: almacén. El A01 lo crea y protege la BD (triggers en <see cref="SqlFunctions"/>).</summary>
internal sealed class AlmacenConfiguration : IEntityTypeConfiguration<Almacen>
{
    public void Configure(EntityTypeBuilder<Almacen> builder)
    {
        builder.ToTable("almacen", t =>
        {
            t.HasCheckConstraint("ck_almacen_codigo", string.Create(
                CultureInfo.InvariantCulture, $"codigo ~ '^[A-Z0-9]{{1,{Almacen.CodigoMaxLength}}}$'"));
            t.HasCheckConstraint("ck_almacen_nombre", SqlChecks.Required("nombre", 1, Almacen.NombreMaxLength));
            // El principal es el A01 y el A01 es el principal.
            t.HasCheckConstraint("ck_almacen_principal_a01", $"(codigo = '{Almacen.CodigoPrincipal}') = es_principal");
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Codigo).HasMaxLength(Almacen.CodigoMaxLength).IsRequired();
        builder.Property(a => a.Nombre).HasMaxLength(Almacen.NombreMaxLength).IsRequired();
        builder.Property(a => a.Activo);

        builder.HasIndex(a => new { a.SucursalId, a.Codigo }).IsUnique();
        builder.HasIndex(a => a.SucursalId).IsUnique().HasFilter("es_principal").HasDatabaseName("ux_almacen_principal");
        builder.HasOne<Sucursal>().WithMany().HasForeignKey(a => a.SucursalId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditColumns();
    }
}
