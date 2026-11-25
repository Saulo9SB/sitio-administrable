namespace Sitio.Domain.Content;

/// <summary>Límites comunes a toda imagen del sitio (RN-08, RN-09).</summary>
public static class ImageLimits
{
    /// <summary>Longitud máxima de la clave de un archivo en el almacenamiento.</summary>
    public const int KeyMaxLength = 300;

    /// <summary>El texto alternativo es obligatorio, de 5 a 150 caracteres.</summary>
    public const int AltMinLength = 5;

    public const int AltMaxLength = 150;

    /// <summary>La leyenda es opcional, de máximo 300 caracteres.</summary>
    public const int CaptionMaxLength = 300;
}
