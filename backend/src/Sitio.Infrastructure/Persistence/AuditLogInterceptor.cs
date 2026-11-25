using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Sitio.Application.Common;
using Sitio.Domain.Auditoria;
using Sitio.Domain.Common;

namespace Sitio.Infrastructure.Persistence;

/// <summary>
/// API-002: por cada alta, cambio, desactivación o baja de una entidad marcada con
/// <see cref="AuditadoAttribute"/>, agrega un renglón a <c>audit_log</c> en el mismo
/// <c>SaveChanges</c> (misma transacción: si el cambio falla, tampoco queda bitácora).
/// </summary>
/// <remarks>
/// - Los nombres son los de las columnas y los enums van como se guardan (<c>publicado</c>).
/// - En un cambio solo se registran las columnas que cambiaron; en alta y baja, todas.
/// - Nunca se copian las columnas de auditoría ni las marcadas con <see cref="NoAuditarAttribute"/>.
/// - Los valores que pone la BD al insertar (p. ej. el SKU) no están todavía en el "después" del alta.
/// </remarks>
public sealed class AuditLogInterceptor(ICurrentUser currentUser, TimeProvider clock) : SaveChangesInterceptor
{
    private static readonly HashSet<string> ColumnasDeAuditoria =
        [nameof(AuditableEntity.CreatedAt), nameof(AuditableEntity.UpdatedAt), nameof(AuditableEntity.UpdatedBy)];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Registrar(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Registrar(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Registrar(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var ahora = clock.GetUtcNow().UtcDateTime;
        var usuario = AuditableEntity.NormalizeUser(currentUser.UserName);
        var renglones = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)
                || entry.Metadata.ClrType.GetCustomAttribute<AuditadoAttribute>() is null)
            {
                continue;
            }

            var renglon = Renglon(entry, usuario, ahora);
            if (renglon is not null)
            {
                renglones.Add(renglon);
            }
        }

        context.AddRange(renglones);
    }

    private static AuditLog? Renglon(EntityEntry entry, string usuario, DateTime ahora)
    {
        var propiedades = entry.Properties.Where(Auditable).ToList();
        var entidad = entry.Metadata.GetTableName() ?? entry.Metadata.ClrType.Name;
        var id = string.Join(",", entry.Properties.Where(p => p.Metadata.IsPrimaryKey()).Select(p => Convert.ToString(p.CurrentValue, System.Globalization.CultureInfo.InvariantCulture)));

        switch (entry.State)
        {
            case EntityState.Added:
                return new AuditLog(entidad, id, AccionAuditoria.Alta, null, AuditoriaJson.Serializar(propiedades.Select(p => Valor(p, p.CurrentValue))), usuario, ahora);

            case EntityState.Deleted:
                return new AuditLog(entidad, id, AccionAuditoria.Baja, AuditoriaJson.Serializar(propiedades.Select(p => Valor(p, p.OriginalValue))), null, usuario, ahora);

            default:
                var cambiadas = propiedades.Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue)).ToList();
                if (cambiadas.Count == 0)
                {
                    return null;
                }

                return new AuditLog(
                    entidad, id, Accion(cambiadas),
                    AuditoriaJson.Serializar(cambiadas.Select(p => Valor(p, p.OriginalValue))),
                    AuditoriaJson.Serializar(cambiadas.Select(p => Valor(p, p.CurrentValue))),
                    usuario, ahora);
        }
    }

    private static bool Auditable(PropertyEntry propiedad) =>
        !ColumnasDeAuditoria.Contains(propiedad.Metadata.Name)
        && !AuditoriaJson.EsSensible(propiedad.Metadata.PropertyInfo);

    /// <summary>Activar/desactivar (bool Activa/Activo, o estado a/desde "inactivo") se distingue de un cambio común.</summary>
    private static AccionAuditoria Accion(List<PropertyEntry> cambiadas)
    {
        foreach (var p in cambiadas)
        {
            if (p.Metadata.Name is "Activa" or "Activo" && p.CurrentValue is bool activa)
            {
                return activa ? AccionAuditoria.Reactivacion : AccionAuditoria.Desactivacion;
            }

            if (p.Metadata.Name == "Estado")
            {
                var antes = Convert.ToString(p.OriginalValue, System.Globalization.CultureInfo.InvariantCulture);
                var despues = Convert.ToString(p.CurrentValue, System.Globalization.CultureInfo.InvariantCulture);
                if (string.Equals(despues, "Inactivo", StringComparison.Ordinal))
                {
                    return AccionAuditoria.Desactivacion;
                }

                if (string.Equals(antes, "Inactivo", StringComparison.Ordinal))
                {
                    return AccionAuditoria.Reactivacion;
                }
            }
        }

        return AccionAuditoria.Cambio;
    }

    private static KeyValuePair<string, object?> Valor(PropertyEntry propiedad, object? valor)
    {
        var converter = propiedad.Metadata.GetValueConverter();
        return new(propiedad.Metadata.GetColumnName(), valor is null || converter is null ? valor : converter.ConvertToProvider(valor));
    }
}

/// <summary>Serialización de los estados para <c>audit_log</c>.</summary>
public static class AuditoriaJson
{
    private static readonly JsonSerializerOptions Opciones = new() { WriteIndented = false };

    public static string Serializar(IEnumerable<KeyValuePair<string, object?>> valores) =>
        JsonSerializer.Serialize(valores.ToDictionary(v => v.Key, v => v.Value, StringComparer.Ordinal), Opciones);

    /// <summary>Una propiedad marcada con <see cref="NoAuditarAttribute"/> nunca va a la bitácora.</summary>
    public static bool EsSensible(PropertyInfo? propiedad) => propiedad?.GetCustomAttribute<NoAuditarAttribute>() is not null;
}
