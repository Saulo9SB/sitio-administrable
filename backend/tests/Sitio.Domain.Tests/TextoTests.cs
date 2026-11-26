using Sitio.Domain.Common;

namespace Sitio.Domain.Tests;

public class TextoTests
{
    [Theory]
    [InlineData("Rosas del Bajío", "rosas-del-bajio")]
    [InlineData("  Pétalos & Co. ", "petalos-co")]
    [InlineData("Dulces Doña Pía", "dulces-dona-pia")]
    [InlineData("TRUPER", "truper")]
    [InlineData("3M---Pro", "3m-pro")]
    [InlineData("¡¡!!", "")]
    public void Slug_removes_accents_and_symbols(string nombre, string esperado) => Assert.Equal(esperado, Texto.Slug(nombre));

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  Hola  ", "Hola")]
    public void Limpio_trims_and_turns_blank_into_null(string? valor, string? esperado) => Assert.Equal(esperado, Texto.Limpio(valor));

    [Theory]
    [InlineData("032180000118359719", true)]
    [InlineData("002010077777777771", true)]
    [InlineData("012180001234567899", true)]
    [InlineData("012180001234567891", false)]   // dígito de control incorrecto
    [InlineData("03218000011835971", false)]    // 17 dígitos
    [InlineData("03218000011835971A", false)]   // letra
    [InlineData(null, false)]
    public void Clabe_checks_length_and_control_digit(string? clabe, bool esperado) => Assert.Equal(esperado, Clabe.EsValida(clabe));

    [Theory]
    [InlineData("7501234567893", true)]   // EAN-13
    [InlineData("4006381333931", true)]   // EAN-13
    [InlineData("036000291452", true)]    // UPC-A
    [InlineData("96385074", true)]        // EAN-8
    [InlineData("7501234567890", false)]  // EAN-13 con verificador incorrecto
    [InlineData("036000291453", false)]   // UPC-A con verificador incorrecto
    [InlineData("96385075", false)]       // EAN-8 con verificador incorrecto
    [InlineData("75012345678", false)]    // 11 dígitos
    [InlineData("750123456789A", false)]  // letra
    [InlineData(null, false)]
    public void Barcode_checks_format_and_check_digit(string? codigo, bool esperado) => Assert.Equal(esperado, CodigoDeBarras.EsValido(codigo));
}
