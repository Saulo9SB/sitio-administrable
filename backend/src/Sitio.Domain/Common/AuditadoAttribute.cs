namespace Sitio.Domain.Common;

/// <summary>
/// La entidad deja rastro en <c>audit_log</c> en cada alta, cambio, desactivación o baja (API-002).
/// Se marca solo lo crítico (productos, catálogos, configuración) para no inflar la bitácora.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AuditadoAttribute : Attribute;

/// <summary>
/// La propiedad nunca se copia a <c>audit_log</c> (hashes de contraseña, secretos, tokens).
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NoAuditarAttribute : Attribute;
