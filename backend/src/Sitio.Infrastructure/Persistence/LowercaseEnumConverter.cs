using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Sitio.Infrastructure.Persistence;

/// <summary>
/// Guarda un enum como texto en minúsculas (<c>SectionLayout.Grid</c> → <c>grid</c>), que es lo
/// que validan los CHECK de la BD y lo que lee el sitio público sin conocer los enums de .NET.
/// </summary>
internal sealed class LowercaseEnumConverter<TEnum>() : ValueConverter<TEnum, string>(
    v => v.ToString().ToLowerInvariant(),
    v => Enum.Parse<TEnum>(v, true))
    where TEnum : struct, Enum
{
    /// <summary>Todos los valores tal como quedan en la BD, para el CHECK <c>col IN (...)</c>.</summary>
    public static IReadOnlyList<string> DbValues { get; } =
        [.. Enum.GetValues<TEnum>().Select(v => v.ToString().ToLowerInvariant())];

    /// <summary>Restricción CHECK que solo admite los valores del enum.</summary>
    public static string CheckIn(string column) => $"{column} IN ('{string.Join("', '", DbValues)}')";

    /// <summary>Longitud de la columna: holgada para agregar valores sin cambiar el tipo.</summary>
    public const int ColumnLength = 20;
}
