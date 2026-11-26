using Sitio.Domain.Common;

namespace Sitio.Domain.Tema;

/// <summary>
/// Paleta del catálogo de temas (DB-047, D-52): solo dos colores, marca y acento. La escala
/// completa y las variantes con contraste AA las calcula el paquete <c>@sitio/tema</c>.
/// Las predefinidas (Base, Ferretería, Florería, Dulcería) no se pueden borrar.
/// </summary>
[Auditado]
public sealed class PaletaTema : AuditableEntity
{
    public const int ClaveMaxLength = 40;
    public const int NombreMaxLength = 60;

    /// <summary>Color en <c>#rrggbb</c>, minúsculas.</summary>
    public const int ColorLength = 7;

    public PaletaTema(string clave, string nombre, string colorMarca, string colorAcento, int orden)
    {
        Clave = clave;
        Nombre = nombre;
        ColorMarca = colorMarca;
        ColorAcento = colorAcento;
        Orden = orden;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>Identificador estable para código y semillas: <c>base</c>, <c>floreria</c>…</summary>
    public string Clave { get; private set; }

    public string Nombre { get; private set; }

    public string ColorMarca { get; private set; }

    public string ColorAcento { get; private set; }

    public bool EsPredefinida { get; private set; }

    public int Orden { get; private set; }
}

/// <summary>
/// Identidad visual elegida por el negocio (DB-047): registro único (id = 1) que apunta a una
/// paleta y puede sobrescribir cualquiera de sus dos colores. También guarda el logo del negocio.
/// </summary>
[Auditado]
public sealed class TemaConfiguracion : AuditableEntity
{
    public const short SingletonId = 1;

    /// <summary>API-069: el alt del logo de identidad va de 3 a 150 caracteres (un nombre corto como "Ana" es válido).</summary>
    public const int LogoAltMinLength = 3;

    public const int LogoAltMaxLength = 150;

    public TemaConfiguracion(Guid paletaId)
    {
        PaletaId = paletaId;
    }

    public short Id { get; private set; } = SingletonId;

    public Guid PaletaId { get; private set; }

    /// <summary>Color de marca personalizado; si es NULL se usa el de la paleta.</summary>
    public string? ColorMarca { get; private set; }

    /// <summary>Color de acento personalizado; si es NULL se usa el de la paleta.</summary>
    public string? ColorAcento { get; private set; }

    public string? LogoClave { get; private set; }

    public string? LogoAlt { get; private set; }

    /// <summary>Elige otra paleta y descarta los colores personalizados (API-068).</summary>
    public void ElegirPaleta(Guid paletaId)
    {
        PaletaId = paletaId;
        ColorMarca = null;
        ColorAcento = null;
    }

    /// <summary>Sobrescribe los dos colores sobre la paleta actual (<c>#rrggbb</c> en minúsculas).</summary>
    public void Personalizar(string colorMarca, string colorAcento)
    {
        ColorMarca = colorMarca;
        ColorAcento = colorAcento;
    }

    /// <summary>API-069: guarda la clave del logo nuevo y su alt (ya validado). Devuelve la clave anterior para borrarla.</summary>
    public string? CambiarLogo(string clave, string alt)
    {
        var anterior = LogoClave;
        LogoClave = clave;
        LogoAlt = alt;
        return anterior;
    }
}
