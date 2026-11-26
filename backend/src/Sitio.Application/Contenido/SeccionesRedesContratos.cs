using FluentValidation;
using Sitio.Application.Common;
using Sitio.Domain.Content;

namespace Sitio.Application.Contenido;

// ---------------- API-021: Secciones ----------------

public sealed record SeccionResumen(
    Guid Id, int SortOrder, string? Title, string Layout, bool IsVisible, int ImageCount, string? ThumbnailKey, Modificacion Modificado);

public sealed record SeccionImagenResponse(Guid Id, string ImageKey, string AltText, string? Caption, int SortOrder, int Width, int Height);

public sealed record SeccionResponse(
    Guid Id, int SortOrder, string? Title, string? Description, string Layout, bool IsVisible,
    IReadOnlyList<SeccionImagenResponse> Images, Modificacion Modificado, IReadOnlyList<string> Avisos);

/// <summary><c>layout</c>: grid (por defecto), carousel o alternating.</summary>
public sealed record GuardarSeccion(string? Title, string? Description, string? Layout, bool IsVisible);

public static class Layouts
{
    public static SectionLayout? Parse(string? valor) =>
        Normalizar.Texto(valor) is not { } v ? SectionLayout.Grid
        : Enum.TryParse<SectionLayout>(v, true, out var layout) && !int.TryParse(v, out _) ? layout : null;

    public static string Texto(SectionLayout layout) => layout.ToString().ToLowerInvariant();
}

public sealed class GuardarSeccionValidator : AbstractValidator<GuardarSeccion>
{
    public GuardarSeccionValidator()
    {
        RuleFor(x => Normalizar.Texto(x.Title)).TextoOpcional(Section.TitleMaxLength).OverridePropertyName("title");
        RuleFor(x => Normalizar.Texto(x.Description)).TextoOpcional(Section.DescriptionMaxLength).OverridePropertyName("description");
        RuleFor(x => Layouts.Parse(x.Layout)).NotNull().WithMessage("Usa grid, carousel o alternating.").OverridePropertyName("layout");
    }
}

/// <summary>Aviso cuando una sección pedida como visible se guardó oculta por no tener imágenes (RN-11).</summary>
public static class AvisosContenido
{
    public const string SeccionOcultaSinImagenes = "seccion_oculta_sin_imagenes";
    public const string DominioNoCoincide = "dominio_no_coincide";
}

// ---------------- API-027: Redes sociales ----------------

public sealed record RedSocialResponse(
    Guid Id, string Network, string? Label, string Url, int SortOrder, bool IsVisible, IReadOnlyList<string> Avisos);

/// <summary><c>network</c>: facebook, instagram, tiktok, youtube, linkedin, x u otra (con etiqueta).</summary>
public sealed record CrearRedSocial(string? Network, string? Url, string? Label, bool IsVisible = true);

public sealed record EditarRedSocial(string? Url, string? Label, bool IsVisible);

public static class Redes
{
    private static readonly Dictionary<SocialNetwork, string[]> Dominios = new()
    {
        [SocialNetwork.Facebook] = ["facebook.com", "fb.com", "fb.me"],
        [SocialNetwork.Instagram] = ["instagram.com", "instagr.am"],
        [SocialNetwork.TikTok] = ["tiktok.com"],
        [SocialNetwork.YouTube] = ["youtube.com", "youtu.be"],
        [SocialNetwork.LinkedIn] = ["linkedin.com"],
        [SocialNetwork.X] = ["x.com", "twitter.com"],
    };

    public static SocialNetwork? Parse(string? valor) =>
        Enum.GetValues<SocialNetwork>().Cast<SocialNetwork?>().FirstOrDefault(n => Texto(n!.Value) == Normalizar.Texto(valor)?.ToLowerInvariant());

    public static string Texto(SocialNetwork red) => red.ToString().ToLowerInvariant();

    /// <summary>RN-21: ¿la URL es de la red elegida? "Otra" acepta cualquier dominio.</summary>
    public static bool DominioCoincide(SocialNetwork red, string url) =>
        !Dominios.TryGetValue(red, out var dominios)
        || (Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && dominios.Any(d => uri.Host.Equals(d, StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase)));
}

public sealed class CrearRedSocialValidator : AbstractValidator<CrearRedSocial>
{
    public CrearRedSocialValidator()
    {
        RuleFor(x => Redes.Parse(x.Network)).NotNull().WithMessage("Usa facebook, instagram, tiktok, youtube, linkedin, x u otra.").OverridePropertyName("network");
        RuleFor(x => Normalizar.Texto(x.Url)).NotEmpty().WithMessage("Es obligatorio.").UrlHttps(FooterSettings.UrlMaxLength).OverridePropertyName("url");
        RuleFor(x => Normalizar.Texto(x.Label))
            .NotEmpty().WithMessage("La red \"otra\" necesita una etiqueta.")
            .When(x => Redes.Parse(x.Network) == SocialNetwork.Otra)
            .OverridePropertyName("label");
        RuleFor(x => Normalizar.Texto(x.Label))
            .Empty().WithMessage("Solo la red \"otra\" lleva etiqueta.")
            .When(x => Redes.Parse(x.Network) is { } r && r != SocialNetwork.Otra)
            .OverridePropertyName("label");
        RuleFor(x => Normalizar.Texto(x.Label))
            .MaximumLength(SocialLink.LabelMaxLength).WithMessage($"Máximo {SocialLink.LabelMaxLength} caracteres.")
            .OverridePropertyName("label");
    }
}

public sealed class EditarRedSocialValidator : AbstractValidator<EditarRedSocial>
{
    public EditarRedSocialValidator()
    {
        RuleFor(x => Normalizar.Texto(x.Url)).NotEmpty().WithMessage("Es obligatorio.").UrlHttps(FooterSettings.UrlMaxLength).OverridePropertyName("url");
        RuleFor(x => Normalizar.Texto(x.Label)).MaximumLength(SocialLink.LabelMaxLength).WithMessage($"Máximo {SocialLink.LabelMaxLength} caracteres.").OverridePropertyName("label");
    }
}

/// <summary>API-023: ocultar o mostrar una sección.</summary>
public sealed record CambiarVisibilidad(bool Visible);

// ---------------- API-024: Imágenes de sección ----------------

/// <summary>
/// API-020 y API-024: reglas del alt (obligatorio, 5–150) y de la leyenda (opcional, ≤ 300) para los
/// formularios multipart, que no pasan por FluentValidation. Mismos mensajes que <see cref="ReglasComunes"/>.
/// Reciben el texto ya normalizado; devuelven el mensaje de error o <c>null</c>.
/// </summary>
public static class TextosImagen
{
    public static string? ErrorAlt(string? alt) =>
        alt is null ? "Es obligatorio."
        : alt.Length is < ImageLimits.AltMinLength or > ImageLimits.AltMaxLength
            ? $"Debe tener entre {ImageLimits.AltMinLength} y {ImageLimits.AltMaxLength} caracteres."
            : null;

    public static string? ErrorLeyenda(string? leyenda) =>
        leyenda is { Length: > ImageLimits.CaptionMaxLength } ? $"Máximo {ImageLimits.CaptionMaxLength} caracteres." : null;
}

/// <summary>API-024: editar el texto alternativo (obligatorio, 5–150) y la leyenda (opcional, ≤ 300) de una imagen de sección.</summary>
public sealed record EditarImagenSeccion(string? Alt, string? Leyenda);

public sealed class EditarImagenSeccionValidator : AbstractValidator<EditarImagenSeccion>
{
    public EditarImagenSeccionValidator()
    {
        RuleFor(x => Normalizar.Texto(x.Alt)).TextoObligatorio(ImageLimits.AltMinLength, ImageLimits.AltMaxLength).OverridePropertyName("alt");
        RuleFor(x => Normalizar.Texto(x.Leyenda)).TextoOpcional(ImageLimits.CaptionMaxLength).OverridePropertyName("leyenda");
    }
}

// ---------------- API-025: Eliminar imagen de sección ----------------

/// <summary>
/// API-025: respuesta de <c>DELETE /section-images/{id}</c>. Si era la última imagen de una sección visible,
/// la sección se oculta (RN-11): <c>SeccionOculta</c> = true, <c>Mensaje</c> lo explica y <c>Seccion.Avisos</c>
/// incluye <see cref="AvisosContenido.SeccionOcultaSinImagenes"/>.
/// </summary>
public sealed record ImagenSeccionEliminada(bool SeccionOculta, string? Mensaje, SeccionResponse Seccion);
