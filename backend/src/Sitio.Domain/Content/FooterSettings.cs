using Sitio.Domain.Common;

namespace Sitio.Domain.Content;

/// <summary>
/// Footer del sitio (DB-006, RF-F02 a RF-F09): registro único y campos fijos, todos opcionales.
/// Lo vacío se guarda como NULL y no se muestra (RN-17). El año del copyright no se guarda (RN-23).
/// </summary>
[Auditado]
public sealed class FooterSettings : AuditableEntity
{
    public const short SingletonId = 1;
    public const int TaglineMaxLength = 160;
    public const int PhoneLength = 10;
    public const int EmailMaxLength = 254;
    public const int AddressMaxLength = 200;
    public const int UrlMaxLength = 500;
    public const int WhatsappMaxDigits = 15;
    public const int WhatsappMessageMaxLength = 200;
    public const int BusinessHoursMaxLength = 200;
    public const int CopyrightNameMaxLength = 120;
    public const int PrivacyNoticeMaxLength = 50_000;

    public short Id { get; private set; } = SingletonId;

    public string? LogoImageKey { get; private set; }

    public string? LogoAlt { get; private set; }

    public string? Tagline { get; private set; }

    /// <summary>10 dígitos, solo números (RN-18).</summary>
    public string? Phone { get; private set; }

    public string? Email { get; private set; }

    public string? Address { get; private set; }

    public string? MapsUrl { get; private set; }

    /// <summary>Código de país + número, solo dígitos, p. ej. 524771234567 (RN-19).</summary>
    public string? WhatsappNumber { get; private set; }

    public string? WhatsappMessage { get; private set; }

    public string? BusinessHours { get; private set; }

    public string? CopyrightName { get; private set; }

    public string? PrivacyNotice { get; private set; }

    /// <summary>API-026: campos fijos ya limpios (vacío = null) y validados. El logo y las redes van aparte.</summary>
    public void Actualizar(
        string? tagline, string? phone, string? email, string? address, string? mapsUrl,
        string? whatsappNumber, string? whatsappMessage, string? businessHours, string? copyrightName, string? privacyNotice)
    {
        Tagline = tagline;
        Phone = phone;
        Email = email;
        Address = address;
        MapsUrl = mapsUrl;
        WhatsappNumber = whatsappNumber;
        WhatsappMessage = whatsappMessage;
        BusinessHours = businessHours;
        CopyrightName = copyrightName;
        PrivacyNotice = privacyNotice;
    }

    /// <summary>API-028: guarda la clave del logo nuevo y su alt (ya validado). Devuelve la clave anterior para borrarla.</summary>
    public string? CambiarLogo(string clave, string alt)
    {
        var anterior = LogoImageKey;
        LogoImageKey = clave;
        LogoAlt = alt;
        return anterior;
    }
}

/// <summary>Red social del footer (RN-21, RN-22).</summary>
public enum SocialNetwork
{
    Facebook,
    Instagram,
    TikTok,
    YouTube,
    LinkedIn,
    X,

    /// <summary>Cualquier otra: es la única que puede repetirse y requiere etiqueta.</summary>
    Otra,
}

/// <summary>Enlace a una red social del footer (DB-006).</summary>
public sealed class SocialLink : AuditableEntity
{
    public const int LabelMaxLength = 40;

    /// <summary>Máximo de redes (RN-22); lo aplica la API.</summary>
    public const int MaxLinks = 10;

    public SocialLink(SocialNetwork network, string url, int sortOrder, string? label = null)
    {
        Network = network;
        Url = url;
        SortOrder = sortOrder;
        Label = label;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public SocialNetwork Network { get; private set; }

    /// <summary>Nombre visible; solo y obligatorio cuando la red es <see cref="SocialNetwork.Otra"/>.</summary>
    public string? Label { get; private set; }

    public string Url { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsVisible { get; private set; } = true;

    /// <summary>API-027: la red no cambia; para otra red se crea un enlace nuevo.</summary>
    public void Editar(string url, string? label, bool isVisible)
    {
        Url = url;
        Label = label;
        IsVisible = isVisible;
    }

    public void CambiarOrden(int sortOrder) => SortOrder = sortOrder;
}
