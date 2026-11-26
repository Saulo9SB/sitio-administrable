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

/// <summary>
/// API-033 (RN-PR06): código de barras EAN-8, UPC-A (12) o EAN-13 con dígito verificador GS1 válido.
/// </summary>
public static class CodigoDeBarras
{
    /// <summary>
    /// Solo dígitos, 8, 12 o 13, y el último es el verificador: de derecha a izquierda (sin el
    /// verificador) los dígitos pesan 3, 1, 3, 1…; el verificador es (10 − suma mod 10) mod 10.
    /// </summary>
    public static bool EsValido(string? codigo)
    {
        if (codigo is null || codigo.Length is not (8 or 12 or 13) || !codigo.All(char.IsAsciiDigit))
        {
            return false;
        }

        var suma = 0;
        for (var i = codigo.Length - 2; i >= 0; i--)
        {
            var peso = (codigo.Length - 2 - i) % 2 == 0 ? 3 : 1;
            suma += (codigo[i] - '0') * peso;
        }

        return (10 - (suma % 10)) % 10 == codigo[^1] - '0';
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
