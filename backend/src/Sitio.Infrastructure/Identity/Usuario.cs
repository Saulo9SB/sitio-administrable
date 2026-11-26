using Microsoft.AspNetCore.Identity;
using Sitio.Domain.Common;

namespace Sitio.Infrastructure.Identity;

/// <summary>
/// Usuario del admin (DB-016) sobre ASP.NET Identity. Vive en Infrastructure porque
/// <see cref="IdentityUser{TKey}"/> es de ASP.NET (el dominio no depende de frameworks).
/// Un solo rol por usuario (doc 04 §11.4); sucursal obligatoria salvo para el Administrador
/// (RN-E13, la exige un trigger). Se desactiva, no se borra (D-11).
/// </summary>
[Auditado]
public sealed class Usuario : IdentityUser<Guid>
{
    public const int NombreMaxLength = 100;

    public Usuario()
    {
        Id = Guid.CreateVersion7();
    }

    public string Nombre { get; set; } = "";

    public Guid RolId { get; set; }

    /// <summary><c>null</c> solo para el Administrador (ve todas las sucursales).</summary>
    public Guid? SucursalId { get; set; }

    public bool Activo { get; set; } = true;

    /// <summary>SEC-003: con contraseña temporal solo puede cambiarla (y cerrar sesión).</summary>
    public bool DebeCambiarContrasena { get; set; }

    /// <summary>Último inicio de sesión correcto (API-003).</summary>
    public DateTime? UltimoAcceso { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public string UpdatedBy { get; set; } = AuditableEntity.SystemUser;

    // Secretos de Identity: nunca van a la bitácora (API-002).
    [NoAuditar]
    public override string? PasswordHash { get => base.PasswordHash; set => base.PasswordHash = value; }

    [NoAuditar]
    public override string? SecurityStamp { get => base.SecurityStamp; set => base.SecurityStamp = value; }

    [NoAuditar]
    public override string? ConcurrencyStamp { get => base.ConcurrencyStamp; set => base.ConcurrencyStamp = value; }
}
