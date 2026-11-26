using System.Buffers.Binary;
using System.Text;
using SkiaSharp;
using Sitio.Infrastructure.Almacenamiento;

namespace Sitio.Integration.Tests.Architecture;

/// <summary>API-017: variantes WebP 400/800/1600 sin metadatos, orientación EXIF aplicada.</summary>
[Trait("Category", "Unit")]
public sealed class ProcesadorImagenesTests : IDisposable
{
    private const string Marca = "GPS-LAT-21.1250-SECRETO";
    private readonly string raiz = Path.Combine(Path.GetTempPath(), "sitio-img-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(raiz))
        {
            Directory.Delete(raiz, recursive: true);
        }
    }

    private static byte[] Jpeg(int ancho, int alto)
    {
        using var bmp = new SKBitmap(ancho, alto);
        using (var lienzo = new SKCanvas(bmp))
        {
            lienzo.Clear(SKColors.SkyBlue);
            using var rojo = new SKPaint { Color = SKColors.Red };
            lienzo.DrawRect(0, 0, ancho / 4f, alto / 4f, rojo); // esquina superior izquierda roja
        }

        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
    }

    /// <summary>Inserta un bloque EXIF (APP1) con orientación y un texto que simula datos de GPS.</summary>
    private static byte[] ConExif(byte[] jpeg, ushort orientacion)
    {
        var texto = Encoding.ASCII.GetBytes(Marca + "\0");
        var tiff = new byte[38 + texto.Length];
        "II"u8.CopyTo(tiff);
        BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(2), 42);
        BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(4), 8);
        BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(8), 2);
        // 0x0112 Orientation, SHORT, 1
        BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(10), 0x0112);
        BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(12), 3);
        BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(14), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(18), orientacion);
        // 0x010E ImageDescription, ASCII
        BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(22), 0x010E);
        BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(24), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(26), (uint)texto.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(30), 38);
        texto.CopyTo(tiff.AsSpan(38));

        var app1 = new byte[4 + 6 + tiff.Length];
        app1[0] = 0xFF;
        app1[1] = 0xE1;
        BinaryPrimitives.WriteUInt16BigEndian(app1.AsSpan(2), (ushort)(2 + 6 + tiff.Length));
        "Exif\0\0"u8.CopyTo(app1.AsSpan(4));
        tiff.CopyTo(app1.AsSpan(10));
        return [.. jpeg[..2], .. app1, .. jpeg[2..]];
    }

    [Fact]
    public void Variants_are_webp_without_exif_and_never_upscaled()
    {
        var original = ConExif(Jpeg(1000, 500), orientacion: 1);
        Assert.Contains(Marca, Encoding.ASCII.GetString(original), StringComparison.Ordinal);

        var variantes = ProcesadorImagenes.Variantes(original);
        Assert.Equal([400, 800, 1600], variantes.Select(v => v.Ancho));
        Assert.Equal([400, 800, 1000], variantes.Select(v => SKBitmap.Decode(v.WebP).Width));
        Assert.Equal(200, SKBitmap.Decode(variantes[0].WebP).Height);
        foreach (var (_, webp) in variantes)
        {
            var texto = Encoding.ASCII.GetString(webp);
            Assert.StartsWith("RIFF", texto, StringComparison.Ordinal);
            Assert.Equal("WEBP", texto[8..12]);
            Assert.DoesNotContain(Marca, texto, StringComparison.Ordinal);
            Assert.DoesNotContain("EXIF", texto, StringComparison.Ordinal);
            Assert.DoesNotContain("Exif", texto, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Exif_orientation_is_applied_before_discarding_it()
    {
        // Orientación 6: la cámara guardó la foto acostada; se ve 500 de ancho × 1000 de alto.
        var variantes = ProcesadorImagenes.Variantes(ConExif(Jpeg(1000, 500), orientacion: 6));
        using var grande = SKBitmap.Decode(variantes[1].WebP);
        Assert.Equal(500, grande.Width);
        Assert.Equal(1000, grande.Height);
        // La esquina roja (arriba a la izquierda en el archivo) queda arriba a la derecha.
        Assert.True(grande.GetPixel(grande.Width - 10, 10).Red > 200);
        Assert.True(grande.GetPixel(10, 10).Blue > 200);
    }

    [Fact]
    public async Task Processing_uploads_three_variants_under_one_base_key()
    {
        var procesador = new ProcesadorImagenes(new AlmacenamientoLocal(raiz));
        var clave = await procesador.ProcesarAsync(Jpeg(2000, 1000), "productos");
        Assert.StartsWith("productos/", clave, StringComparison.Ordinal);
        foreach (var ancho in ProcesadorImagenes.Anchos)
        {
            Assert.True(File.Exists(Path.Combine(raiz, "productos", clave["productos/".Length..], $"{ancho}.webp")), $"{ancho}");
        }
    }

    [Fact]
    public async Task Unreadable_file_uploads_nothing()
    {
        var procesador = new ProcesadorImagenes(new AlmacenamientoLocal(raiz));
        await Assert.ThrowsAsync<InvalidOperationException>(() => procesador.ProcesarAsync([1, 2, 3, 4], "productos"));
        Assert.False(Directory.Exists(raiz) && Directory.EnumerateFiles(raiz, "*", SearchOption.AllDirectories).Any());
    }
}
