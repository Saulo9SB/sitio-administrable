using Microsoft.Extensions.Logging;
using SkiaSharp;
using Sitio.Application.Common;

namespace Sitio.Infrastructure.Almacenamiento;

/// <summary>
/// API-017: recodifica una imagen ya validada (API-016) a WebP en 400, 800 y 1600 px de ancho y
/// sube las tres variantes a <c>&lt;clave&gt;/&lt;ancho&gt;.webp</c>; se guarda solo la clave base.
/// Recodificar descarta todos los metadatos (EXIF con GPS, perfil, comentarios): Skia no los copia
/// al WebP. Antes se aplica la orientación EXIF para que la foto del celular no quede girada.
/// Nunca se agranda: si la original mide 900 px, la de "1600" mide 900. SkiaSharp es MIT (sin el
/// riesgo de licencia comercial de ImageSharp).
/// </summary>
public sealed partial class ProcesadorImagenes(IAlmacenamiento almacenamiento, ILogger<ProcesadorImagenes>? log = null)
{
    public static readonly int[] Anchos = [400, 800, 1600];

    public const int CalidadWebP = 80;

    /// <summary>Procesa y sube; devuelve la clave base (<c>productos/0193…</c>). Si algo falla, borra lo ya subido.</summary>
    public async Task<string> ProcesarAsync(byte[] contenido, string prefijo, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        var clave = ClavesAlmacenamiento.Nueva(prefijo);
        var subidas = new List<string>();
        try
        {
            foreach (var (ancho, webp) in Variantes(contenido))
            {
                var destino = $"{clave}/{ancho}.webp";
                using var flujo = new MemoryStream(webp, writable: false);
                await almacenamiento.SubirAsync(flujo, destino, "image/webp", ct).ConfigureAwait(false);
                subidas.Add(destino);
            }
        }
        catch
        {
            foreach (var s in subidas)
            {
                try
                {
                    await almacenamiento.BorrarAsync(s, CancellationToken.None).ConfigureAwait(false);
                }
                catch (AlmacenamientoException)
                {
                    // Queda huérfano; no tapa el error original.
                }
            }

            throw;
        }

        return clave;
    }

    /// <summary>
    /// API-018: al reemplazar o quitar una imagen, borra las tres variantes de la clave anterior.
    /// Se llama después de guardar la clave nueva en la BD; si el almacenamiento falla, se registra
    /// en el log (para limpiar huérfanos) y la operación del usuario NO se revierte.
    /// </summary>
    public async Task BorrarAnteriorAsync(string? claveAnterior, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(claveAnterior))
        {
            return;
        }

        foreach (var ancho in Anchos)
        {
            var destino = $"{claveAnterior}/{ancho}.webp";
            try
            {
                await almacenamiento.BorrarAsync(destino, ct).ConfigureAwait(false);
            }
            catch (AlmacenamientoException e)
            {
                LogHuerfano(log ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<ProcesadorImagenes>.Instance, destino, e.Message);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Imagen huérfana para limpiar: {Clave} ({Error})")]
    private static partial void LogHuerfano(ILogger logger, string clave, string error);

    /// <summary>
    /// API-069 / API-028: un logo se guarda en <b>un solo archivo</b> (no en tres anchos): PNG o WebP
    /// recodificado a WebP de máximo <see cref="AnchoLogo"/> px (sin EXIF), o el SVG ya sanitizado tal
    /// cual con <c>image/svg+xml</c>. La clave guardada en la BD es la ruta completa del archivo, con
    /// extensión (<c>tema/logo/0193….webp</c> o <c>….svg</c>), para que el sitio sepa cómo servirlo.
    /// </summary>
    public const int AnchoLogo = 800;

    /// <summary>Recodifica un logo PNG/WebP ya validado y lo sube; devuelve la clave completa (<c>…/0193….webp</c>).</summary>
    public async Task<string> ProcesarLogoAsync(byte[] contenido, string prefijo, CancellationToken ct = default)
    {
        var webp = RecodificarWebP(contenido, AnchoLogo);
        var clave = ClavesAlmacenamiento.Nueva(prefijo) + ".webp";
        using var flujo = new MemoryStream(webp, writable: false);
        await almacenamiento.SubirAsync(flujo, clave, "image/webp", ct).ConfigureAwait(false);
        return clave;
    }

    /// <summary>Sube un logo SVG <b>ya sanitizado</b> (SanitizadorSvg); devuelve la clave completa (<c>…/0193….svg</c>).</summary>
    public async Task<string> GuardarSvgAsync(byte[] svgSanitizado, string prefijo, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(svgSanitizado);
        var clave = ClavesAlmacenamiento.Nueva(prefijo) + ".svg";
        using var flujo = new MemoryStream(svgSanitizado, writable: false);
        await almacenamiento.SubirAsync(flujo, clave, "image/svg+xml", ct).ConfigureAwait(false);
        return clave;
    }

    /// <summary>
    /// API-069 / API-028: borra un archivo único (el logo anterior). Igual que
    /// <see cref="BorrarAnteriorAsync"/>: se llama después de guardar la clave nueva y, si falla, solo se registra.
    /// </summary>
    public async Task BorrarArchivoAsync(string? clave, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(clave))
        {
            return;
        }

        try
        {
            await almacenamiento.BorrarAsync(clave, ct).ConfigureAwait(false);
        }
        catch (AlmacenamientoException e)
        {
            LogHuerfano(log ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<ProcesadorImagenes>.Instance, clave, e.Message);
        }
    }

    /// <summary>Una sola imagen WebP de máximo <paramref name="anchoMaximo"/> px de ancho (nunca se agranda).</summary>
    public static byte[] RecodificarWebP(byte[] contenido, int anchoMaximo)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        using var original = Decodificar(contenido);
        return Escalar(original, anchoMaximo);
    }

    /// <summary>Las tres variantes WebP en memoria (para probarlas sin subir).</summary>
    public static IReadOnlyList<(int Ancho, byte[] WebP)> Variantes(byte[] contenido)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        using var original = Decodificar(contenido);
        var resultado = new List<(int, byte[])>(Anchos.Length);
        foreach (var ancho in Anchos)
        {
            resultado.Add((ancho, Escalar(original, ancho)));
        }

        return resultado;
    }

    private static byte[] Escalar(SKBitmap original, int ancho)
    {
        var w = Math.Min(ancho, original.Width);
        var h = Math.Max(1, (int)Math.Round(original.Height * (double)w / original.Width));
        using var escalada = original.Resize(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul),
            new SKSamplingOptions(SKCubicResampler.Mitchell));
        using var imagen = SKImage.FromBitmap(escalada ?? throw new InvalidOperationException("No se pudo escalar la imagen."));
        using var datos = imagen.Encode(SKEncodedImageFormat.Webp, CalidadWebP)
            ?? throw new InvalidOperationException("No se pudo codificar la imagen en WebP.");
        return datos.ToArray();
    }

    private static SKBitmap Decodificar(byte[] contenido)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(contenido))
            ?? throw new InvalidOperationException("El archivo no es una imagen que se pueda leer.");
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var bitmap = new SKBitmap(info);
        if (codec.GetPixels(info, bitmap.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            bitmap.Dispose();
            throw new InvalidOperationException("No se pudo leer la imagen.");
        }

        return Orientar(bitmap, codec.EncodedOrigin);
    }

    /// <summary>Aplica la orientación EXIF (rotaciones y espejos) y devuelve la imagen derecha.</summary>
    private static SKBitmap Orientar(SKBitmap b, SKEncodedOrigin origen)
    {
        if (origen is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
        {
            return b;
        }

        var girada = origen is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var destino = new SKBitmap(girada ? b.Height : b.Width, girada ? b.Width : b.Height, b.ColorType, b.AlphaType);
        using (var lienzo = new SKCanvas(destino))
        {
            var (w, h) = (b.Width, b.Height);
            switch (origen)
            {
                case SKEncodedOrigin.TopRight: lienzo.Scale(-1, 1, w / 2f, 0); break;
                case SKEncodedOrigin.BottomRight: lienzo.RotateDegrees(180, w / 2f, h / 2f); break;
                case SKEncodedOrigin.BottomLeft: lienzo.Scale(1, -1, 0, h / 2f); break;
                case SKEncodedOrigin.LeftTop: lienzo.Translate(h, 0); lienzo.RotateDegrees(90); lienzo.Scale(1, -1, 0, h / 2f); break;
                case SKEncodedOrigin.RightTop: lienzo.Translate(h, 0); lienzo.RotateDegrees(90); break;
                case SKEncodedOrigin.RightBottom: lienzo.Translate(0, w); lienzo.RotateDegrees(270); lienzo.Scale(1, -1, 0, h / 2f); break;
                case SKEncodedOrigin.LeftBottom: lienzo.Translate(0, w); lienzo.RotateDegrees(270); break;
            }

            using var imagen = SKImage.FromBitmap(b);
            lienzo.DrawImage(imagen, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        }

        b.Dispose();
        return destino;
    }
}
