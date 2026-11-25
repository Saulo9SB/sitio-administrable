using System.Globalization;
using System.Text;

namespace Sitio.Domain.Common;

/// <summary>Utilidades de texto compartidas por la API y las reglas de negocio.</summary>
public static class Texto
{
    /// <summary>Recorta espacios; un texto vacío o de solo espacios se vuelve <c>null</c> (así se guarda en la BD).</summary>
    public static string? Limpio(string? valor)
    {
        var recortado = valor?.Trim();
        return string.IsNullOrEmpty(recortado) ? null : recortado;
    }

    /// <summary>
    /// Slug para URL a partir de un nombre: minúsculas, sin acentos (ñ → n), y cualquier otro
    /// carácter convertido en un guion simple. "Pétalos & Co." → "petalos-co".
    /// </summary>
    public static string Slug(string nombre)
    {
        ArgumentNullException.ThrowIfNull(nombre);
        var sinAcentos = new StringBuilder(nombre.Length);
        foreach (var c in nombre.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sinAcentos.Append(c);
            }
        }

        var slug = new StringBuilder(sinAcentos.Length);
        foreach (var c in sinAcentos.ToString().ToLowerInvariant())
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                slug.Append(c);
            }
            else if (slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }
        }

        return slug.ToString().TrimEnd('-');
    }
}

/// <summary>CLABE interbancaria de 18 dígitos (Banxico).</summary>
public static class Clabe
{
    private static readonly int[] Pesos = [3, 7, 1];

    /// <summary>
    /// 18 dígitos y dígito de control válido: suma de (dígito × peso 3, 7, 1…) módulo 10 sobre los
    /// primeros 17; el control es (10 − suma mod 10) mod 10.
    /// </summary>
    public static bool EsValida(string? clabe)
    {
        if (clabe is null || clabe.Length != 18 || !clabe.All(char.IsAsciiDigit))
        {
            return false;
        }

        var suma = 0;
        for (var i = 0; i < 17; i++)
        {
            suma += (clabe[i] - '0') * Pesos[i % 3] % 10;
        }

        return (10 - (suma % 10)) % 10 == clabe[17] - '0';
    }
}
