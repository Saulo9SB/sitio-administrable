namespace Sitio.Domain.Sat;

/// <summary>Régimen fiscal del SAT (c_RegimenFiscal). Clave de 3 dígitos, p. ej. "612".</summary>
public sealed class RegimenFiscal
{
    public RegimenFiscal(string clave, string descripcion, bool aplicaFisica, bool aplicaMoral)
    {
        Clave = clave;
        Descripcion = descripcion;
        AplicaFisica = aplicaFisica;
        AplicaMoral = aplicaMoral;
    }

    public string Clave { get; private set; }

    public string Descripcion { get; private set; }

    public bool AplicaFisica { get; private set; }

    public bool AplicaMoral { get; private set; }
}

/// <summary>Uso del CFDI (c_UsoCFDI). Clave alfanumérica, p. ej. "G03".</summary>
public sealed class UsoCfdi
{
    public UsoCfdi(string clave, string descripcion, bool aplicaFisica, bool aplicaMoral)
    {
        Clave = clave;
        Descripcion = descripcion;
        AplicaFisica = aplicaFisica;
        AplicaMoral = aplicaMoral;
    }

    public string Clave { get; private set; }

    public string Descripcion { get; private set; }

    public bool AplicaFisica { get; private set; }

    public bool AplicaMoral { get; private set; }
}

/// <summary>
/// Compatibilidad régimen ↔ uso CFDI (columna "Régimen Fiscal Receptor" de c_UsoCFDI).
/// CFDI 4.0 rechaza una factura cuyo uso no sea compatible con el régimen del receptor.
/// </summary>
public sealed class RegimenFiscalUsoCfdi
{
    public RegimenFiscalUsoCfdi(string regimenFiscalClave, string usoCfdiClave)
    {
        RegimenFiscalClave = regimenFiscalClave;
        UsoCfdiClave = usoCfdiClave;
    }

    public string RegimenFiscalClave { get; private set; }

    public string UsoCfdiClave { get; private set; }
}
