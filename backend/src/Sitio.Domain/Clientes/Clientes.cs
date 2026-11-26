using Sitio.Domain.Common;
using Sitio.Domain.Empresas;

namespace Sitio.Domain.Clientes;

/// <summary>
/// Tipo de venta (DB-028, doc 05 §5). Define el método de pago del CFDI: contado → PUE, crédito → PPD.
/// En v1 solo Contado está activo; Crédito viene en la semilla, inactivo.
/// </summary>
[Auditado]
public sealed class TipoVenta : AuditableEntity
{
    public const int ClaveMaxLength = 10;
    public const int NombreMaxLength = 60;
    public const string Contado = "CONT";

    public TipoVenta(string clave, string nombre, bool esCredito, int diasCredito, string metodoPagoSat, string? formaPagoSat)
    {
        Clave = clave;
        Nombre = nombre;
        EsCredito = esCredito;
        DiasCredito = diasCredito;
        MetodoPagoSat = metodoPagoSat;
        FormaPagoSat = formaPagoSat;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public string Clave { get; private set; }

    public string Nombre { get; private set; }

    public bool EsCredito { get; private set; }

    public int DiasCredito { get; private set; }

    /// <summary>c_MetodoPago: PUE (una exhibición) o PPD (parcialidades o diferido).</summary>
    public string MetodoPagoSat { get; private set; }

    /// <summary>c_FormaPago por omisión; en contado depende de cómo pague (null), en crédito "99".</summary>
    public string? FormaPagoSat { get; private set; }

    public bool Activo { get; private set; } = true;

    public void Editar(string nombre) => Nombre = nombre;

    public void CambiarEstado(bool activo) => Activo = activo;
}

/// <summary>
/// Cliente (DB-028, doc 05 §2-3). El genérico (público en general) lleva los datos fiscales fijos;
/// el que factura, los suyos completos. Un teléfono pertenece a un solo cliente, sea el principal o
/// el de un contacto.
/// </summary>
[Auditado]
public sealed class Cliente : AuditableEntity
{
    public const int TelefonoLength = 10;
    public const int NombreMaxLength = 150;
    public const int RazonSocialMaxLength = 254;
    public const int CalleMaxLength = 100;
    public const int NumeroMaxLength = 20;
    public const int ColoniaMaxLength = 200;
    public const int CiudadMaxLength = 120;
    public const int EstadoMaxLength = 60;
    public const string RfcGenerico = "XAXX010101000";
    public const string RazonSocialGenerico = "PUBLICO EN GENERAL";
    public const string RegimenGenerico = "616";
    public const string UsoGenerico = "S01";

    public Cliente(string telefono, string nombre, Guid tipoVentaId)
    {
        Telefono = telefono;
        Nombre = nombre;
        TipoVentaId = tipoVentaId;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>10 dígitos, sin lada internacional. Es el del contacto principal.</summary>
    public string Telefono { get; private set; }

    public string Nombre { get; private set; }

    public bool EsGenerico { get; private set; }

    public Guid TipoVentaId { get; private set; }

    public TipoPersona? TipoPersona { get; private set; }

    public string? Rfc { get; private set; }

    /// <summary>Como en la constancia, sin régimen capital, en mayúsculas.</summary>
    public string? RazonSocial { get; private set; }

    public Guid? RegimenCapitalId { get; private set; }

    public string? RegimenFiscal { get; private set; }

    public string? UsoCfdi { get; private set; }

    public string? Calle { get; private set; }

    public string? NoExterior { get; private set; }

    public string? NoInterior { get; private set; }

    public string? Colonia { get; private set; }

    public string? Ciudad { get; private set; }

    public string? Estado { get; private set; }

    public string? CodigoPostal { get; private set; }

    /// <summary>c_Pais, por omisión MEX.</summary>
    public string Pais { get; private set; } = "MEX";

    public bool Activo { get; private set; } = true;

    /// <summary>Lo creó la web al pedir factura: el admin debe revisar sus datos.</summary>
    public bool DatosPorRevisar { get; private set; }

    /// <summary>Público en general: datos fiscales fijos; el CP es el de quien vende.</summary>
    public void HacerGenerico(string codigoPostalVenta)
    {
        EsGenerico = true;
        TipoPersona = null;
        Rfc = RfcGenerico;
        RazonSocial = RazonSocialGenerico;
        RegimenCapitalId = null;
        RegimenFiscal = RegimenGenerico;
        UsoCfdi = UsoGenerico;
        CodigoPostal = codigoPostalVenta;
    }

    /// <summary>Datos ya normalizados (RFC y razón social en mayúsculas).</summary>
    public void FijarDatosFiscales(TipoPersona tipoPersona, string rfc, string razonSocial, Guid? regimenCapitalId,
        string regimenFiscal, string usoCfdi, string codigoPostal)
    {
        EsGenerico = false;
        TipoPersona = tipoPersona;
        Rfc = rfc;
        RazonSocial = razonSocial;
        RegimenCapitalId = tipoPersona == Empresas.TipoPersona.Moral ? regimenCapitalId : null;
        RegimenFiscal = regimenFiscal;
        UsoCfdi = usoCfdi;
        CodigoPostal = codigoPostal;
    }

    public void FijarDomicilio(string? calle, string? noExterior, string? noInterior, string? colonia, string? ciudad, string? estado, string pais)
    {
        Calle = calle;
        NoExterior = noExterior;
        NoInterior = noInterior;
        Colonia = colonia;
        Ciudad = ciudad;
        Estado = estado;
        Pais = pais;
    }

    public void Editar(string telefono, string nombre, Guid tipoVentaId)
    {
        Telefono = telefono;
        Nombre = nombre;
        TipoVentaId = tipoVentaId;
    }

    public void CambiarEstado(bool activo) => Activo = activo;

    public void MarcarRevisado() => DatosPorRevisar = false;
}

public enum EstadoContacto { Aprobado, Pendiente, Rechazado }

/// <summary>Contacto del cliente (DB-028, doc 05 §4): comprador, contador, residente de obra…</summary>
[Auditado]
public sealed class ClienteContacto : AuditableEntity
{
    public const int NombreMaxLength = 150;
    public const int CorreoMaxLength = 254;

    public ClienteContacto(Guid clienteId, string nombre, string? telefono, string? correo, bool recibeFacturas, bool esPrincipal,
        EstadoContacto estado)
    {
        ClienteId = clienteId;
        Nombre = nombre;
        Telefono = telefono;
        Correo = correo;
        RecibeFacturas = recibeFacturas;
        EsPrincipal = esPrincipal;
        Estado = estado;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid ClienteId { get; private set; }

    public string Nombre { get; private set; }

    public string? Telefono { get; private set; }

    public string? Correo { get; private set; }

    /// <summary>A su correo se envían las facturas; exige correo.</summary>
    public bool RecibeFacturas { get; private set; }

    public bool EsPrincipal { get; private set; }

    /// <summary>Pendiente: lo agregó la web y el admin debe confirmar que es del cliente.</summary>
    public EstadoContacto Estado { get; private set; }

    public bool Activo { get; private set; } = true;

    /// <summary>El principal lleva el teléfono del cliente.</summary>
    public void CambiarTelefono(string? telefono) => Telefono = telefono;

    /// <summary>API-063: datos ya normalizados y validados.</summary>
    public void Editar(string nombre, string? telefono, string? correo, bool recibeFacturas, EstadoContacto estado)
    {
        Nombre = nombre;
        Telefono = telefono;
        Correo = correo;
        RecibeFacturas = recibeFacturas;
        Estado = estado;
    }

    public void MarcarPrincipal(bool principal) => EsPrincipal = principal;

    public void CambiarEstado(bool activo) => Activo = activo;

    /// <summary>API-064: el admin confirma que el contacto pendiente es del cliente; ya sirve para facturar.</summary>
    public void Aprobar() => Estado = EstadoContacto.Aprobado;

    /// <summary>
    /// API-064: el contacto pendiente no es del cliente. Se conserva el registro (auditoría) pero se
    /// desactiva, lo que libera su teléfono para otro cliente (índice y trigger filtran por activo).
    /// </summary>
    public void Rechazar()
    {
        Estado = EstadoContacto.Rechazado;
        Activo = false;
        EsPrincipal = false;
    }
}
