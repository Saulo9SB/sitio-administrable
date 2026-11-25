using System.Globalization;

namespace Sitio.Infrastructure.Persistence;

/// <summary>
/// Expresiones SQL de las restricciones CHECK más comunes. Las reglas viven también en la BD
/// para que ningún camino (API, script, consola) pueda guardar un dato inválido.
/// Los nombres de columna van en snake_case, tal como quedan en la tabla.
/// </summary>
internal static class SqlChecks
{
    /// <summary>Texto obligatorio sin espacios sobrantes en los extremos y de longitud entre <paramref name="min"/> y <paramref name="max"/>.</summary>
    public static string Required(string column, int min, int max) => string.Create(
        CultureInfo.InvariantCulture,
        $"{column} = btrim({column}) AND char_length({column}) BETWEEN {min} AND {max}");

    /// <summary>Texto opcional: NULL, o no vacío y de máximo <paramref name="max"/> caracteres. Lo vacío se guarda como NULL.</summary>
    public static string Optional(string column, int max) => string.Create(
        CultureInfo.InvariantCulture,
        $"{column} IS NULL OR (btrim({column}) <> '' AND char_length({column}) <= {max})");

    /// <summary>Texto opcional con longitud mínima: NULL, o entre <paramref name="min"/> y <paramref name="max"/> caracteres.</summary>
    public static string Optional(string column, int min, int max) => string.Create(
        CultureInfo.InvariantCulture,
        $"{column} IS NULL OR ({column} = btrim({column}) AND char_length({column}) BETWEEN {min} AND {max})");

    /// <summary>Las dos columnas tienen valor o ninguna (p. ej. imagen y su texto alternativo).</summary>
    public static string BothOrNeither(string first, string second) =>
        $"({first} IS NULL) = ({second} IS NULL)";

    /// <summary>URL opcional que empieza con https:// (RN-21).</summary>
    public static string OptionalHttps(string column, int max) => string.Create(
        CultureInfo.InvariantCulture,
        $"{column} IS NULL OR ({column} LIKE 'https://_%' AND char_length({column}) <= {max})");

    /// <summary>Entero positivo (orden 1, 2, 3…, dimensiones).</summary>
    public static string Positive(string column) => $"{column} > 0";

    /// <summary>Tabla de registro único: el id siempre vale 1.</summary>
    public static string Singleton(string column = "id") => $"{column} = 1";
}
