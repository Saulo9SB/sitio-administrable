using Sitio.Domain.Common;

namespace Sitio.Domain.Empresas;

public enum TipoPersona { Fisica, Moral }

/// <summary>
/// Empresa emisora (DB-012, doc 04 §2 y 07 §8). Hoy hay una sola (D-23), pero la tabla conserva
/// su id para abrir varias sin migrar. La razón social va sin régimen capital (CFDI 4.0).
/// </summary>
[Auditado]
public sealed class Empresa : AuditableEntity
{
    public const int AbreviaturaMaxLength = 10;
    public const int RazonSocialMaxLength = 254;
    public const int NombreComercialMaxLength = 120;
    public const int RfcMoralLength = 12;
    public const int RfcFisicaLength = 13;
    public const int CodigoPostalLength = 5;

    /// <summary>Formato del RFC (doc 04 §2): 3 letras (moral) o 4 (física), fecha y homoclave.</summary>
    public const string RfcPattern = "^[A-ZÑ&]{3,4}[0-9]{6}[A-Z0-9]{3}$";

    public Empresa(string abreviatura, string razonSocial, TipoPersona tipoPersona, string rfc,
        string regimenFiscal, string usoCfdi, string codigoPostalFiscal)
    {
        Abreviatura = abreviatura;
        RazonSocial = razonSocial;
        TipoPersona = tipoPersona;
        Rfc = rfc;
        RegimenFiscal = regimenFiscal;
        UsoCfdi = usoCfdi;
        CodigoPostalFiscal = codigoPostalFiscal;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>Mayúsculas y números, única: <c>FERRLEON</c>.</summary>
    public string Abreviatura { get; private set; }

    public string RazonSocial { get; private set; }

    public string? NombreComercial { get; private set; }

    public TipoPersona TipoPersona { get; private set; }

    public string Rfc { get; private set; }

    /// <summary>Clave SAT c_RegimenFiscal, que aplique al tipo de persona.</summary>
    public string RegimenFiscal { get; private set; }

    /// <summary>Solo persona moral.</summary>
    public Guid? RegimenCapitalId { get; private set; }

    /// <summary>Uso CFDI predeterminado (PE-05), que aplique al tipo de persona.</summary>
    public string UsoCfdi { get; private set; }

    /// <summary>Código postal del domicilio fiscal (07 §8), obligatorio en CFDI 4.0.</summary>
    public string CodigoPostalFiscal { get; private set; }

    public string? LogoClave { get; private set; }

    public string? LogoAlt { get; private set; }

    public bool Activa { get; private set; } = true;

    /// <summary>API-009: datos ya normalizados y validados. Persona física → sin régimen capital.</summary>
    public void Editar(string abreviatura, string razonSocial, string? nombreComercial, TipoPersona tipoPersona, string rfc,
        string regimenFiscal, Guid? regimenCapitalId, string usoCfdi, string codigoPostalFiscal)
    {
        Abreviatura = abreviatura;
        RazonSocial = razonSocial;
        NombreComercial = nombreComercial;
        TipoPersona = tipoPersona;
        Rfc = rfc;
        RegimenFiscal = regimenFiscal;
        RegimenCapitalId = tipoPersona == TipoPersona.Moral ? regimenCapitalId : null;
        UsoCfdi = usoCfdi;
        CodigoPostalFiscal = codigoPostalFiscal;
    }

    public void CambiarEstado(bool activa) => Activa = activa;
}
