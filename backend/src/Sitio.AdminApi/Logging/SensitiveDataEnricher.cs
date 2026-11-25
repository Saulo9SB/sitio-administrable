using Serilog.Core;
using Serilog.Events;

namespace Sitio.AdminApi.Logging;

/// <summary>
/// Enmascara en los logs cualquier propiedad cuyo nombre sugiera un secreto
/// (password, token, secret, authorization, cookie...), también dentro de objetos
/// y listas. Es la última defensa: el código no debe loguear cuerpos de petición.
/// </summary>
public sealed class SensitiveDataEnricher : ILogEventEnricher
{
    public const string Mask = "***";

    private static readonly string[] SensitiveFragments =
    [
        "password", "contrasena", "contraseña", "pwd", "secret", "token",
        "authorization", "cookie", "apikey", "api_key", "accesskey", "clave",
    ];

    public static bool IsSensitive(string propertyName)
    {
        ArgumentNullException.ThrowIfNull(propertyName);
        var name = propertyName.Replace("-", string.Empty, StringComparison.Ordinal);
        return SensitiveFragments.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase));
    }

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        ArgumentNullException.ThrowIfNull(logEvent);

        foreach (var (name, value) in logEvent.Properties.ToList())
        {
            var masked = IsSensitive(name) ? new ScalarValue(Mask) : MaskNested(value);
            if (!ReferenceEquals(masked, value))
            {
                logEvent.AddOrUpdateProperty(new LogEventProperty(name, masked));
            }
        }
    }

    /// <summary>Devuelve el mismo objeto si no hubo nada que enmascarar.</summary>
    private static LogEventPropertyValue MaskNested(LogEventPropertyValue value)
    {
        switch (value)
        {
            case StructureValue structure:
            {
                var changed = false;
                var properties = structure.Properties.Select(p =>
                {
                    var masked = IsSensitive(p.Name) ? new ScalarValue(Mask) : MaskNested(p.Value);
                    changed |= !ReferenceEquals(masked, p.Value);
                    return new LogEventProperty(p.Name, masked);
                }).ToList();
                return changed ? new StructureValue(properties, structure.TypeTag) : value;
            }

            case DictionaryValue dictionary:
            {
                var changed = false;
                var elements = dictionary.Elements.Select(e =>
                {
                    var key = e.Key.Value?.ToString() ?? string.Empty;
                    var masked = IsSensitive(key) ? new ScalarValue(Mask) : MaskNested(e.Value);
                    changed |= !ReferenceEquals(masked, e.Value);
                    return new KeyValuePair<ScalarValue, LogEventPropertyValue>(e.Key, masked);
                }).ToList();
                return changed ? new DictionaryValue(elements) : value;
            }

            case SequenceValue sequence:
            {
                var elements = sequence.Elements.Select(MaskNested).ToList();
                return elements.Where((e, i) => !ReferenceEquals(e, sequence.Elements[i])).Any()
                    ? new SequenceValue(elements)
                    : value;
            }

            default:
                return value;
        }
    }
}
