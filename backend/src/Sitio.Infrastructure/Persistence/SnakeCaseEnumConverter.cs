using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Sitio.Infrastructure.Persistence;

/// <summary>
/// Guarda un enum como texto en snake_case (<c>EfectivoMostrador</c> → <c>efectivo_mostrador</c>).
/// Para claves de varias palabras que lee el sitio público; las de una palabra usan
/// <see cref="LowercaseEnumConverter{TEnum}"/>.
/// </summary>
internal sealed class SnakeCaseEnumConverter<TEnum>() : ValueConverter<TEnum, string>(
    v => ToDb(v),
    v => Enum.Parse<TEnum>(v.Replace("_", string.Empty, StringComparison.Ordinal), true))
    where TEnum : struct, Enum
{
    public static IReadOnlyList<string> DbValues { get; } = [.. Enum.GetValues<TEnum>().Select(ToDb)];

    public static string CheckIn(string column) => $"{column} IN ('{string.Join("', '", DbValues)}')";

    public const int ColumnLength = 30;

    public static string ToDb(TEnum value) =>
        SnakeCaseEnumConverterRegex.WordBoundary().Replace(value.ToString(), "$1_$2").ToLowerInvariant();
}

internal static partial class SnakeCaseEnumConverterRegex
{
    [GeneratedRegex("([a-z0-9])([A-Z])")]
    public static partial Regex WordBoundary();
}
