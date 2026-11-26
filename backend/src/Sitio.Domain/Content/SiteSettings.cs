using Sitio.Domain.Common;

namespace Sitio.Domain.Content;

/// <summary>
/// Configuración del Home (DB-004, RN-01 a RN-04): registro único que solo se edita.
/// La tabla <c>site_settings</c> tiene exactamente una fila, con <see cref="Id"/> = 1.
/// </summary>
[Auditado]
public sealed class SiteSettings : AuditableEntity
{
    public const short SingletonId = 1;
    public const int TitleMinLength = 3;
    public const int TitleMaxLength = 120;
    public const int ObjectiveMinLength = 10;
    public const int ObjectiveMaxLength = 1000;

    public SiteSettings(string title, string objective)
    {
        Title = title;
        Objective = objective;
    }

    public short Id { get; private set; } = SingletonId;

    public string Title { get; private set; }

    public string Objective { get; private set; }

    /// <summary>Clave del hero en el almacenamiento. Sin hero, el sitio muestra el color de marca (RN-04).</summary>
    public string? HeroImageKey { get; private set; }

    /// <summary>Texto alternativo del hero; existe si y solo si existe <see cref="HeroImageKey"/>.</summary>
    public string? HeroImageAlt { get; private set; }

    /// <summary>API-019: textos ya limpios (sin espacios en los extremos) y validados.</summary>
    public void Actualizar(string title, string objective)
    {
        Title = title;
        Objective = objective;
    }

    /// <summary>API-020: nueva imagen principal (clave ya subida) con su texto alternativo ya validado.</summary>
    public void CambiarHero(string imageKey, string alt)
    {
        HeroImageKey = imageKey;
        HeroImageAlt = alt;
    }
}
