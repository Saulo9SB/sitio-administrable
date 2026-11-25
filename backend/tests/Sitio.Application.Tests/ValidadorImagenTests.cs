using System.Buffers.Binary;
using Sitio.Application.Imagenes;

namespace Sitio.Application.Tests;

/// <summary>API-016: formato por firma de bytes, peso y ancho mínimo por uso.</summary>
public class ValidadorImagenTests
{
    internal static byte[] Png(int ancho, int alto)
    {
        var b = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13 }.CopyTo(b, 0);
        "IHDR"u8.CopyTo(b.AsSpan(12));
        BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(16), ancho);
        BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(20), alto);
        return b;
    }

    /// <summary>JPEG mínimo: SOI, un APP0 y un SOF0 con las dimensiones.</summary>
    private static byte[] Jpeg(int ancho, int alto)
    {
        var b = new List<byte> { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00, 0xFF, 0xC0, 0x00, 0x11, 0x08 };
        b.AddRange([(byte)(alto >> 8), (byte)alto, (byte)(ancho >> 8), (byte)ancho, 3]);
        b.AddRange(new byte[12]);
        return [.. b];
    }

    private static byte[] WebPExtendido(int ancho, int alto)
    {
        var b = new byte[30];
        "RIFF"u8.CopyTo(b);
        "WEBP"u8.CopyTo(b.AsSpan(8));
        "VP8X"u8.CopyTo(b.AsSpan(12));
        var w = ancho - 1;
        var h = alto - 1;
        b[24] = (byte)w; b[25] = (byte)(w >> 8); b[26] = (byte)(w >> 16);
        b[27] = (byte)h; b[28] = (byte)(h >> 8); b[29] = (byte)(h >> 16);
        return b;
    }

    [Fact]
    public void Png_is_read_by_signature()
    {
        var r = ValidadorImagen.Validar(Png(1920, 1080), UsoImagen.Hero);
        Assert.True(r.Valida);
        Assert.Equal((FormatoImagen.Png, 1920, 1080), (r.Formato!.Value, r.Ancho, r.Alto));
    }

    [Fact]
    public void Jpeg_dimensions_come_from_the_SOF_segment()
    {
        var r = ValidadorImagen.Validar(Jpeg(1024, 768), UsoImagen.Producto);
        Assert.Equal((FormatoImagen.Jpeg, 1024, 768), (r.Formato!.Value, r.Ancho, r.Alto));
    }

    [Fact]
    public void Extended_webp_is_accepted()
    {
        var r = ValidadorImagen.Validar(WebPExtendido(800, 600), UsoImagen.Seccion);
        Assert.Equal((FormatoImagen.WebP, 800, 600), (r.Formato!.Value, r.Ancho, r.Alto));
    }

    [Fact]
    public void Renamed_executable_is_rejected_as_invalid_format()
    {
        byte[] exe = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0x00, 0x00];
        Assert.Equal(ValidadorImagen.FormatoInvalido, ValidadorImagen.Validar(exe, UsoImagen.Producto).Codigo);
    }

    [Fact]
    public void Truncated_png_is_rejected() =>
        Assert.Equal(ValidadorImagen.FormatoInvalido, ValidadorImagen.Validar(Png(1000, 1000).AsSpan(0, 20), UsoImagen.Producto).Codigo);

    [Theory]
    [InlineData(UsoImagen.Hero, 1599, false)]
    [InlineData(UsoImagen.Hero, 1600, true)]
    [InlineData(UsoImagen.Seccion, 799, false)]
    [InlineData(UsoImagen.Producto, 800, true)]
    public void Minimum_width_depends_on_use(UsoImagen uso, int ancho, bool valida)
    {
        var r = ValidadorImagen.Validar(Png(ancho, 600), uso);
        Assert.Equal(valida, r.Valida);
        if (!valida)
        {
            Assert.Equal(ValidadorImagen.ImagenMuyPequena, r.Codigo);
        }
    }

    [Fact]
    public void Over_5_mb_is_rejected()
    {
        var grande = new byte[ValidadorImagen.TamanoMaximo + 1];
        Png(2000, 2000).CopyTo(grande, 0);
        Assert.Equal(ValidadorImagen.ArchivoMuyGrande, ValidadorImagen.Validar(grande, UsoImagen.Hero).Codigo);
    }
}
