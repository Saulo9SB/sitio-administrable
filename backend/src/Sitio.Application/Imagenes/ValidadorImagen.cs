using System.Buffers.Binary;

namespace Sitio.Application.Imagenes;

/// <summary>Para qué se sube la imagen: define el ancho mínimo (API-016).</summary>
public enum UsoImagen { Hero, Seccion, Producto, Logo }

public enum FormatoImagen { Jpeg, Png, WebP }

/// <summary>Resultado: o la imagen es válida (con formato y dimensiones reales) o trae el código de error.</summary>
public sealed record ImagenValidada(bool Valida, string? Codigo, string? Mensaje, FormatoImagen? Formato, int Ancho, int Alto)
{
    public static ImagenValidada Error(string codigo, string mensaje) => new(false, codigo, mensaje, null, 0, 0);
}

/// <summary>
/// API-016: valida una imagen por su <b>contenido</b>, no por la extensión ni el Content-Type:
/// firma de bytes (JPG, PNG o WebP), tamaño máximo y ancho mínimo según el uso. Las dimensiones
/// se leen de la cabecera del formato sin decodificar la imagen (un .exe renombrado a .jpg no
/// tiene firma JPG y se rechaza antes de tocar nada más).
/// </summary>
public static class ValidadorImagen
{
    public const long TamanoMaximo = 5 * 1024 * 1024;

    public const string FormatoInvalido = "formato_invalido";
    public const string ArchivoMuyGrande = "archivo_muy_grande";
    public const string ImagenMuyPequena = "imagen_muy_pequena";

    /// <summary>Ancho mínimo por uso (hero 1600, sección y producto 800, logo 200).</summary>
    public static int AnchoMinimo(UsoImagen uso) => uso switch
    {
        UsoImagen.Hero => 1600,
        UsoImagen.Seccion or UsoImagen.Producto => 800,
        _ => 200,
    };

    public static ImagenValidada Validar(ReadOnlySpan<byte> contenido, UsoImagen uso)
    {
        if (contenido.Length > TamanoMaximo)
        {
            return ImagenValidada.Error(ArchivoMuyGrande, "La imagen pesa más de 5 MB.");
        }

        var leida = Leer(contenido);
        if (leida is null)
        {
            return ImagenValidada.Error(FormatoInvalido, "El archivo no es una imagen JPG, PNG o WebP válida.");
        }

        var (formato, ancho, alto) = leida.Value;
        var minimo = AnchoMinimo(uso);
        if (ancho < minimo)
        {
            return ImagenValidada.Error(ImagenMuyPequena, $"La imagen mide {ancho} px de ancho; se necesitan al menos {minimo} px.");
        }

        return new ImagenValidada(true, null, null, formato, ancho, alto);
    }

    /// <summary>Formato y dimensiones según la firma, o <c>null</c> si no es un formato aceptado o está truncada.</summary>
    public static (FormatoImagen Formato, int Ancho, int Alto)? Leer(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 24 && b[..8].SequenceEqual(FirmaPng) && b.Slice(12, 4).SequenceEqual("IHDR"u8))
        {
            return Positivas(FormatoImagen.Png, BinaryPrimitives.ReadInt32BigEndian(b[16..]), BinaryPrimitives.ReadInt32BigEndian(b[20..]));
        }

        if (b.Length >= 4 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF)
        {
            return LeerJpeg(b);
        }

        if (b.Length >= 30 && b[..4].SequenceEqual("RIFF"u8) && b.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return LeerWebP(b);
        }

        return null;
    }

    private static ReadOnlySpan<byte> FirmaPng => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static (FormatoImagen, int, int)? Positivas(FormatoImagen formato, int ancho, int alto) =>
        ancho > 0 && alto > 0 ? (formato, ancho, alto) : null;

    /// <summary>Recorre los segmentos hasta un SOFn (C0–CF salvo C4, C8 y CC), que trae alto y ancho.</summary>
    private static (FormatoImagen, int, int)? LeerJpeg(ReadOnlySpan<byte> b)
    {
        var i = 2;
        while (i + 9 < b.Length)
        {
            if (b[i] != 0xFF)
            {
                return null;
            }

            var marcador = b[i + 1];
            if (marcador == 0xFF)
            {
                i++;
                continue;
            }

            if (marcador is 0xD8 or 0x01 or >= 0xD0 and <= 0xD7)
            {
                i += 2;
                continue;
            }

            var largo = BinaryPrimitives.ReadUInt16BigEndian(b[(i + 2)..]);
            if (marcador is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
            {
                var alto = BinaryPrimitives.ReadUInt16BigEndian(b[(i + 5)..]);
                var ancho = BinaryPrimitives.ReadUInt16BigEndian(b[(i + 7)..]);
                return Positivas(FormatoImagen.Jpeg, ancho, alto);
            }

            if (largo < 2)
            {
                return null;
            }

            i += 2 + largo;
        }

        return null;
    }

    /// <summary>WebP con pérdida (VP8), sin pérdida (VP8L) o extendido (VP8X).</summary>
    private static (FormatoImagen, int, int)? LeerWebP(ReadOnlySpan<byte> b)
    {
        var chunk = b.Slice(12, 4);
        if (chunk.SequenceEqual("VP8 "u8) && b[23] == 0x9D && b[24] == 0x01 && b[25] == 0x2A)
        {
            return Positivas(FormatoImagen.WebP,
                BinaryPrimitives.ReadUInt16LittleEndian(b[26..]) & 0x3FFF,
                BinaryPrimitives.ReadUInt16LittleEndian(b[28..]) & 0x3FFF);
        }

        if (chunk.SequenceEqual("VP8L"u8) && b[20] == 0x2F)
        {
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(b[21..]);
            return Positivas(FormatoImagen.WebP, (int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }

        if (chunk.SequenceEqual("VP8X"u8))
        {
            var ancho = 1 + (b[24] | (b[25] << 8) | (b[26] << 16));
            var alto = 1 + (b[27] | (b[28] << 8) | (b[29] << 16));
            return Positivas(FormatoImagen.WebP, ancho, alto);
        }

        return null;
    }
}
