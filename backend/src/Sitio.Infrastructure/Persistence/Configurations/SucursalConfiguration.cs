using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Empresas;
using Sitio.Infrastructure.Identity;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>
/// DB-013: sucursal. Abreviatura única por empresa; nombre único por empresa normalizado
/// (<c>ux_sucursal_empresa_nombre</c>, índice sobre expresión creado con SQL).
/// </summary>
internal sealed class SucursalConfiguration : IEntityTypeConfiguration<Sucursal>
{
    public void Configure(EntityTypeBuilder<Sucursal> builder)
    {
        builder.ToTable("sucursal", t =>
        {
            t.HasCheckConstraint("ck_sucursal_abreviatura", string.Create(
                CultureInfo.InvariantCulture, $"abreviatura ~ '^[A-Z0-9]{{1,{Sucursal.AbreviaturaMaxLength}}}$'"));
            t.HasCheckConstraint("ck_sucursal_nombre", SqlChecks.Required("nombre", 1, Sucursal.NombreMaxLength));
            t.HasCheckConstraint("ck_sucursal_direccion", SqlChecks.Optional("direccion", Sucursal.DireccionMaxLength));
            t.HasCheckConstraint("ck_sucursal_telefono", "telefono IS NULL OR telefono ~ '^[0-9]{10}$'");
            t.HasCheckConstraint("ck_sucursal_horario", SqlChecks.Optional("horario", Sucursal.HorarioMaxLength));
            t.HasCheckConstraint("ck_sucursal_mapa_url", SqlChecks.OptionalHttps("mapa_url", Sucursal.MapaUrlMaxLength));
            t.HasCheckConstraint("ck_sucursal_codigo_postal", "codigo_postal IS NULL OR codigo_postal ~ '^[0-9]{5}$'");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Abreviatura).HasMaxLength(Sucursal.AbreviaturaMaxLength).IsRequired();
        builder.Property(s => s.Nombre).HasMaxLength(Sucursal.NombreMaxLength).IsRequired();
        builder.Property(s => s.Direccion).HasMaxLength(Sucursal.DireccionMaxLength);
        builder.Property(s => s.Telefono).HasMaxLength(Sucursal.TelefonoLength);
        builder.Property(s => s.Horario).HasMaxLength(Sucursal.HorarioMaxLength);
        builder.Property(s => s.MapaUrl).HasMaxLength(Sucursal.MapaUrlMaxLength);
        builder.Property(s => s.CodigoPostal).HasColumnType("char(5)");
        builder.Property(s => s.Activa);

        builder.HasIndex(s => new { s.EmpresaId, s.Abreviatura }).IsUnique();
        builder.HasOne<Empresa>().WithMany().HasForeignKey(s => s.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        // DB-016: el encargado es un usuario del admin (D-24).
        builder.HasOne<Usuario>().WithMany().HasForeignKey(s => s.EncargadoId).OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_sucursal_usuario_encargado_id");
        builder.ConfigureAuditColumns();
    }
}
