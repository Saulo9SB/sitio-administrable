using FluentValidation;
using Sitio.Application.Common;
using Sitio.Domain.Content;

namespace Sitio.Application.Contenido;

/// <summary>Quién y cuándo modificó por última vez (D-11). Va en toda respuesta de edición.</summary>
public sealed record Modificacion(DateTime UpdatedAt, string UpdatedBy);

// ---------------- API-019: Home ----------------

public sealed record HomeResponse(string Title, string Objective, string? HeroImageKey, string? HeroImageAlt, Modificacion Modificado);

public sealed record ActualizarHome(string? Title, string? Objective);

public sealed class ActualizarHomeValidator : AbstractValidator<ActualizarHome>
{
    public ActualizarHomeValidator()
    {
        RuleFor(x => Normalizar.Texto(x.Title)).TextoObligatorio(SiteSettings.TitleMinLength, SiteSettings.TitleMaxLength).OverridePropertyName("title");
        RuleFor(x => Normalizar.Texto(x.Objective)).TextoObligatorio(SiteSettings.ObjectiveMinLength, SiteSettings.ObjectiveMaxLength).OverridePropertyName("objective");
    }
}

// ---------------- API-026: Footer (campos fijos) ----------------

public sealed record FooterResponse(
    string? LogoImageKey, string? LogoAlt, string? Tagline, string? Phone, string? Email, string? Address, string? MapsUrl,
    string? WhatsappNumber, string? WhatsappMessage, string? BusinessHours, string? CopyrightName, string? PrivacyNotice,
    Modificacion Modificado);

/// <summary>
/// Teléfono y WhatsApp se aceptan con espacios, guiones, paréntesis o "+" y se guardan solo con
/// dígitos. Lo vacío se guarda como null.
/// </summary>
public sealed record ActualizarFooter(
    string? Tagline, string? Phone, string? Email, string? Address, string? MapsUrl,
    string? WhatsappNumber, string? WhatsappMessage, string? BusinessHours, string? CopyrightName, string? PrivacyNotice);

public sealed class ActualizarFooterValidator : AbstractValidator<ActualizarFooter>
{
    public ActualizarFooterValidator()
    {
        RuleFor(x => Normalizar.Texto(x.Tagline)).TextoOpcional(FooterSettings.TaglineMaxLength).OverridePropertyName("tagline");
        RuleFor(x => Normalizar.Digitos(x.Phone))
            .Matches($"^[0-9]{{{FooterSettings.PhoneLength}}}$").WithMessage("El teléfono debe tener 10 dígitos.")
            .OverridePropertyName("phone");
        RuleFor(x => Normalizar.Texto(x.Email))
            .MaximumLength(FooterSettings.EmailMaxLength).WithMessage($"Máximo {FooterSettings.EmailMaxLength} caracteres.")
            .EmailAddress().WithMessage("El correo no es válido.")
            .OverridePropertyName("email");
        RuleFor(x => Normalizar.Texto(x.Address)).TextoOpcional(FooterSettings.AddressMaxLength).OverridePropertyName("address");
        RuleFor(x => Normalizar.Texto(x.MapsUrl)).UrlHttps(FooterSettings.UrlMaxLength).OverridePropertyName("mapsUrl");
        RuleFor(x => Normalizar.Digitos(x.WhatsappNumber))
            .Matches($"^[1-9][0-9]{{10,{FooterSettings.WhatsappMaxDigits - 1}}}$")
            .WithMessage("El WhatsApp va con código de país: 11 a 15 dígitos (52 + 10 en México).")
            .OverridePropertyName("whatsappNumber");
        RuleFor(x => Normalizar.Texto(x.WhatsappMessage)).TextoOpcional(FooterSettings.WhatsappMessageMaxLength).OverridePropertyName("whatsappMessage");
        RuleFor(x => x.WhatsappMessage)
            .Must((footer, mensaje) => Normalizar.Texto(mensaje) is null || Normalizar.Digitos(footer.WhatsappNumber) is not null)
            .WithMessage("El mensaje de WhatsApp necesita un número.")
            .OverridePropertyName("whatsappMessage");
        RuleFor(x => Normalizar.Texto(x.BusinessHours)).TextoOpcional(FooterSettings.BusinessHoursMaxLength).OverridePropertyName("businessHours");
        RuleFor(x => Normalizar.Texto(x.CopyrightName)).TextoOpcional(FooterSettings.CopyrightNameMaxLength).OverridePropertyName("copyrightName");
        RuleFor(x => Normalizar.Texto(x.PrivacyNotice)).TextoOpcional(FooterSettings.PrivacyNoticeMaxLength).OverridePropertyName("privacyNotice");
    }
}
