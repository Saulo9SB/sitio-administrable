namespace Sitio.Domain.Sat;

/// <summary>
/// Asentamiento del catálogo nacional de códigos postales de SEPOMEX (DB-010): un código postal
/// tiene una o varias colonias, cada una con su municipio y estado. Se carga con la utilidad
/// <c>importar-sepomex</c>; no se edita desde la aplicación.
/// </summary>
public sealed class CodigoPostal
{
    public const int AsentamientoMaxLength = 200;
    public const int TipoMaxLength = 60;
    public const int MunicipioMaxLength = 120;
    public const int EstadoMaxLength = 60;
    public const int CiudadMaxLength = 120;

    public CodigoPostal(string cp, string asentamiento, string tipoAsentamiento, string municipio, string estado, string? ciudad)
    {
        Cp = cp;
        Asentamiento = asentamiento;
        TipoAsentamiento = tipoAsentamiento;
        Municipio = municipio;
        Estado = estado;
        Ciudad = ciudad;
    }

    public long Id { get; private set; }

    /// <summary>Cinco dígitos, con ceros a la izquierda ("01000").</summary>
    public string Cp { get; private set; }

    /// <summary>Nombre de la colonia, fraccionamiento, barrio…</summary>
    public string Asentamiento { get; private set; }

    public string TipoAsentamiento { get; private set; }

    public string Municipio { get; private set; }

    public string Estado { get; private set; }

    public string? Ciudad { get; private set; }
}
