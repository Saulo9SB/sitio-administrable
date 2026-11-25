namespace Sitio.Domain.Common;

/// <summary>
/// Base de las entidades auditables (DB-002). Los tres campos los llena el interceptor
/// de SaveChanges de Infrastructure; el código de negocio no los asigna.
/// Columnas: <c>created_at</c>, <c>updated_at</c> (timestamptz, UTC) y <c>updated_by</c>.
/// </summary>
public abstract class AuditableEntity
{
    /// <summary>Usuario que se registra cuando no hay uno autenticado (procesos de sistema).</summary>
    public const string SystemUser = "system";

    public const int UpdatedByMaxLength = 100;

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public string UpdatedBy { get; private set; } = SystemUser;

    /// <summary>Marca la entidad como recién creada. Solo lo llama el interceptor.</summary>
    public void MarkCreated(DateTime utcNow, string user)
    {
        CreatedAt = EnsureUtc(utcNow);
        MarkUpdated(utcNow, user);
    }

    /// <summary>Marca la entidad como modificada. Solo lo llama el interceptor.</summary>
    public void MarkUpdated(DateTime utcNow, string user)
    {
        UpdatedAt = EnsureUtc(utcNow);
        UpdatedBy = NormalizeUser(user);
    }

    /// <summary>Usuario no vacío y de longitud válida; sin usuario, <see cref="SystemUser"/>.</summary>
    public static string NormalizeUser(string? user)
    {
        if (string.IsNullOrWhiteSpace(user))
        {
            return SystemUser;
        }

        var trimmed = user.Trim();
        return trimmed.Length <= UpdatedByMaxLength ? trimmed : trimmed[..UpdatedByMaxLength];
    }

    private static DateTime EnsureUtc(DateTime value) => value.Kind == DateTimeKind.Utc
        ? value
        : throw new ArgumentException("Las fechas de auditoría deben estar en UTC.", nameof(value));
}
