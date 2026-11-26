using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sitio.Domain.Empresas;
using Sitio.Domain.Seguridad;
using Sitio.Infrastructure.Identity;

namespace Sitio.Infrastructure.Persistence.Configurations;

/// <summary>
/// DB-016: usuarios (ASP.NET Identity), roles con permisos y la sucursal de cada usuario.
/// Las tablas de Identity se renombran a español en snake_case (usuario, usuario_claim…).
/// Reglas que cruzan tablas (sucursal obligatoria salvo Administrador, rol de sistema intocable)
/// van en triggers (<see cref="SqlFunctions.CreateReglasSeguridad"/>).
/// </summary>
internal sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("usuario", t => t.HasCheckConstraint("ck_usuario_nombre", SqlChecks.Required("nombre", 1, Usuario.NombreMaxLength)));
        builder.Property(u => u.Nombre).HasMaxLength(Usuario.NombreMaxLength).IsRequired();
        builder.Property(u => u.Activo);
        builder.Property(u => u.UltimoAcceso).HasColumnType("timestamptz");
        builder.Property(u => u.CreatedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(u => u.UpdatedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(u => u.UpdatedBy).HasMaxLength(Domain.Common.AuditableEntity.UpdatedByMaxLength).IsRequired();
        builder.HasOne<Rol>().WithMany().HasForeignKey(u => u.RolId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Sucursal>().WithMany().HasForeignKey(u => u.SucursalId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RolConfiguration : IEntityTypeConfiguration<Rol>
{
    public void Configure(EntityTypeBuilder<Rol> builder)
    {
        builder.ToTable("rol", t => t.HasCheckConstraint("ck_rol_nombre", SqlChecks.Required("nombre", 1, Rol.NombreMaxLength)));
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Nombre).HasMaxLength(Rol.NombreMaxLength).IsRequired();
        builder.Property(r => r.EsSistema);
        builder.Property(r => r.Activo);
        builder.ConfigureAuditColumns();
    }
}

internal sealed class PermisoConfiguration : IEntityTypeConfiguration<Permiso>
{
    public void Configure(EntityTypeBuilder<Permiso> builder)
    {
        builder.ToTable("permiso", t => t.HasCheckConstraint("ck_permiso_clave", "clave ~ '^[a-z_]+\\.[a-z_]+$'"));
        builder.HasKey(p => p.Clave);
        builder.Property(p => p.Clave).HasMaxLength(Permiso.ClaveMaxLength);
        builder.Property(p => p.Descripcion).HasMaxLength(Permiso.DescripcionMaxLength).IsRequired();
    }
}

internal sealed class RolPermisoConfiguration : IEntityTypeConfiguration<RolPermiso>
{
    public void Configure(EntityTypeBuilder<RolPermiso> builder)
    {
        builder.ToTable("rol_permiso");
        builder.HasKey(rp => new { rp.RolId, rp.Permiso });
        builder.Property(rp => rp.Permiso).HasMaxLength(Permiso.ClaveMaxLength);
        builder.HasOne<Rol>().WithMany().HasForeignKey(rp => rp.RolId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Permiso>().WithMany().HasForeignKey(rp => rp.Permiso).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Nombres en español para las tablas auxiliares de Identity.</summary>
internal static class IdentityTablas
{
    public static void Renombrar(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("usuario_claim");
        modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("usuario_login");
        modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("usuario_token");
        modelBuilder.Entity<Usuario>().HasMany<IdentityUserClaim<Guid>>().WithOne().HasForeignKey(c => c.UserId).HasConstraintName("fk_usuario_claim_usuario_user_id");
        modelBuilder.Entity<Usuario>().HasMany<IdentityUserLogin<Guid>>().WithOne().HasForeignKey(l => l.UserId).HasConstraintName("fk_usuario_login_usuario_user_id");
        modelBuilder.Entity<Usuario>().HasMany<IdentityUserToken<Guid>>().WithOne().HasForeignKey(t => t.UserId).HasConstraintName("fk_usuario_token_usuario_user_id");
    }
}
