namespace Sitio.Domain.Auditoria;

public enum AccionAuditoria { Alta, Cambio, Desactivacion, Reactivacion, Baja }

/// <summary>
/// Renglón de la bitácora de auditoría (DB-033). Solo se agregan renglones: nadie los edita ni
/// los borra (trigger en la BD y privilegios de <c>rol_admin_api</c>). Lo llena el interceptor de
/// API-002 con el estado antes y después, sin campos sensibles.
/// </summary>
public sealed class AuditLog
{
    public const int EntidadMaxLength = 60;
    public const int EntidadIdMaxLength = 64;
    public const int UsuarioMaxLength = 100;

    public AuditLog(string entidad, string entidadId, AccionAuditoria accion, string? antes, string? despues, string usuario, DateTime ocurridoAt)
    {
        Entidad = entidad;
        EntidadId = entidadId;
        Accion = accion;
        Antes = antes;
        Despues = despues;
        Usuario = usuario;
        OcurridoAt = ocurridoAt;
    }

    /// <summary>Consecutivo (identity): también da el orden exacto de los cambios.</summary>
    public long Id { get; private set; }

    /// <summary>Tabla o agregado: "producto", "existencia"…</summary>
    public string Entidad { get; private set; }

    /// <summary>Id del registro como texto (uuid, o "1" en los registros únicos).</summary>
    public string EntidadId { get; private set; }

    public AccionAuditoria Accion { get; private set; }

    /// <summary>JSON del estado anterior; <c>null</c> en un alta.</summary>
    public string? Antes { get; private set; }

    /// <summary>JSON del estado nuevo; <c>null</c> en una baja.</summary>
    public string? Despues { get; private set; }

    public string Usuario { get; private set; }

    public DateTime OcurridoAt { get; private set; }
}
