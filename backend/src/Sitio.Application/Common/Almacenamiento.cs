using System.Text.RegularExpressions;

namespace Sitio.Application.Common;

/// <summary>
/// API-015: almacenamiento de archivos (imágenes). En producción es Cloudflare R2; en desarrollo, una
/// carpeta local. Quien sube elige la clave; las claves son únicas por versión (nunca se
/// sobrescribe un archivo: reemplazar = subir con clave nueva y borrar la anterior, API-018).
/// </summary>
public interface IAlmacenamiento
{
    Task SubirAsync(Stream contenido, string clave, string contentType, CancellationToken ct = default);

    /// <summary>Borra el archivo; si no existe, no hace nada.</summary>
    Task BorrarAsync(string clave, CancellationToken ct = default);
}

/// <summary>Falla del almacenamiento tras los reintentos. <see cref="Transitoria"/>: vale la pena intentar más tarde.</summary>
public sealed class AlmacenamientoException : Exception
{
    public AlmacenamientoException()
    {
    }

    public AlmacenamientoException(string message)
        : base(message)
    {
    }

    public AlmacenamientoException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public AlmacenamientoException(string message, bool transitoria, Exception? innerException = null)
        : base(message, innerException)
    {
        Transitoria = transitoria;
    }

    public bool Transitoria { get; }
}

public static partial class ClavesAlmacenamiento
{
    /// <summary>Clave nueva y única bajo un prefijo: <c>productos/0193f7a2c1…</c>.</summary>
    public static string Nueva(string prefijo)
    {
        if (!ClaveValida(prefijo))
        {
            throw new ArgumentException($"Prefijo inválido: {prefijo}", nameof(prefijo));
        }

        return $"{prefijo}/{Guid.CreateVersion7():N}";
    }

    /// <summary>Solo minúsculas, dígitos, "-", "_", "." y "/" entre segmentos; sin "..", sin "/" al inicio o al final.</summary>
    public static bool ClaveValida(string? clave) =>
        clave is { Length: > 0 and <= 200 } && Formato().IsMatch(clave) && !clave.Contains("..", StringComparison.Ordinal);

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]*(/[a-z0-9][a-z0-9._-]*)*$")]
    private static partial Regex Formato();
}
