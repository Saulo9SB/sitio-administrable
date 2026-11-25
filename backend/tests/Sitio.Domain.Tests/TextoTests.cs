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
}
