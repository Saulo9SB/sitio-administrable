using Sitio.Domain.Common;

namespace Sitio.Domain.Content;

/// <summary>Diseño de una sección en el sitio público (RN-16, D-08). En la BD: grid, carousel, alternating.</summary>
public enum SectionLayout
{
    Grid,
    Carousel,
    Alternating,
}

/// <summary>
/// Sección del Home (DB-005): título y texto opcionales, diseño, orden y visibilidad.
/// Una sección nueva nace oculta (HU-02 CA1); RN-11 (visible solo con imágenes) lo valida la API.
/// </summary>
public sealed class Section : AuditableEntity
{
    public const int TitleMaxLength = 120;
    public const int DescriptionMaxLength = 2000;

    /// <summary>Límites prácticos de RN-14; los aplica la API. El de imágenes también la BD (trigger, API-024).</summary>
    public const int MaxSections = 50;
    public const int MaxImagesPerSection = 30;

    private readonly List<SectionImage> images = [];

    public Section(int sortOrder, SectionLayout layout = SectionLayout.Grid)
    {
        SortOrder = sortOrder;
        Layout = layout;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public string? Title { get; private set; }

    public string? Description { get; private set; }

    public SectionLayout Layout { get; private set; }

    /// <summary>Posición 1, 2, 3…, única entre secciones (RN-12).</summary>
    public int SortOrder { get; private set; }

    public bool IsVisible { get; private set; }

    public IReadOnlyCollection<SectionImage> Images => images;

    /// <summary>API-021: datos ya limpios. La visibilidad la decide el endpoint según RN-11.</summary>
    public void Editar(string? title, string? description, SectionLayout layout, bool isVisible)
    {
        Title = title;
        Description = description;
        Layout = layout;
        IsVisible = isVisible;
    }

    public void CambiarOrden(int sortOrder) => SortOrder = sortOrder;
}

/// <summary>Imagen de una sección, con texto alternativo obligatorio y leyenda opcional (RN-08, RN-09).</summary>
public sealed class SectionImage : AuditableEntity
{
    public SectionImage(Guid sectionId, string imageKey, string altText, int sortOrder, int width, int height)
    {
        SectionId = sectionId;
        ImageKey = imageKey;
        AltText = altText;
        SortOrder = sortOrder;
        Width = width;
        Height = height;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid SectionId { get; private set; }

    public string ImageKey { get; private set; }

    public string AltText { get; private set; }

    public string? Caption { get; private set; }

    /// <summary>Posición dentro de la sección, única por sección.</summary>
    public int SortOrder { get; private set; }

    /// <summary>Dimensiones del original en píxeles, para reservar espacio y evitar saltos (CLS).</summary>
    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>API-024: texto alternativo y leyenda ya limpios y validados (leyenda vacía → null).</summary>
    public void Editar(string altText, string? caption)
    {
        AltText = altText;
        Caption = caption;
    }

    /// <summary>API-025: cambia el archivo (clave y dimensiones) y conserva alt, leyenda y orden.</summary>
    public void ReemplazarArchivo(string imageKey, int width, int height)
    {
        ImageKey = imageKey;
        Width = width;
        Height = height;
    }

    /// <summary>API-025: nueva posición dentro de la sección (reordenar o recompactar tras eliminar).</summary>
    public void CambiarOrden(int sortOrder) => SortOrder = sortOrder;
}
