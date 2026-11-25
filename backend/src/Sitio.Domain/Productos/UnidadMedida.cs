using Sitio.Domain.Common;

namespace Sitio.Domain.Productos;

/// <summary>Unidad de venta y su clave SAT (DB-018).</summary>
[Auditado]
public sealed class UnidadMedida : AuditableEntity
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string Clave { get; private set; }
    public string Nombre { get; private set; }
    public string Abreviatura { get; private set; }
    public string? NombrePlural { get; private set; }
    public string ClaveUnidadSat { get; private set; }
    public bool AceptaDecimales { get; private set; }
    public short Decimales { get; private set; }
    public decimal CantidadMinima { get; private set; }
    public decimal Incremento { get; private set; }
    public bool Activa { get; private set; } = true;

    public UnidadMedida(string clave, string nombre, string abreviatura, string? nombrePlural,
        string claveUnidadSat, bool aceptaDecimales, short decimales,
        decimal cantidadMinima, decimal incremento)
    {
        Clave = clave;
        Nombre = nombre;
        Abreviatura = abreviatura;
        NombrePlural = nombrePlural;
        ClaveUnidadSat = claveUnidadSat;
        AceptaDecimales = aceptaDecimales;
        Decimales = decimales;
        CantidadMinima = cantidadMinima;
        Incremento = incremento;
    }

    public void Editar(string nombre, string abreviatura, string? nombrePlural, string claveUnidadSat,
        bool aceptaDecimales, short decimales, decimal cantidadMinima, decimal incremento)
    {
        Nombre = nombre;
        Abreviatura = abreviatura;
        NombrePlural = nombrePlural;
        ClaveUnidadSat = claveUnidadSat;
        AceptaDecimales = aceptaDecimales;
        Decimales = decimales;
        CantidadMinima = cantidadMinima;
        Incremento = incremento;
    }

    public void CambiarEstado(bool activa) => Activa = activa;
}
