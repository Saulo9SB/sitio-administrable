using Sitio.Domain.Common;

namespace Sitio.Domain.Productos;

/// <summary>
/// Marca de producto (DB-049, D-54): Truper, Rosas del Bajío, De la Rosa… Un producto puede
/// tener cero, una o varias marcas (DB-051). No confundir con el tema (colores y logo del negocio).
/// </summary>
[Auditado]
public sealed class Marca : AuditableEntity
{
    public const int NombreMaxLength = 80;
    public const int SlugMaxLength = 80;

    public Marca(string nombre, string slug, int orden)
    {
        Nombre = nombre;
        Slug = slug;
        Orden = orden;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>Único entre marcas activas sin importar mayúsculas, acentos ni espacios dobles.</summary>
    public string Nombre { get; private set; }

    /// <summary>Para la URL del filtro (<c>/productos?marca=truper</c>). Único entre todas las marcas.</summary>
    public string Slug { get; private set; }

    /// <summary>Una marca inactiva no se ofrece para productos nuevos ni aparece en filtros.</summary>
    public bool Activa { get; private set; } = true;

    public int Orden { get; private set; }

    public string? LogoClave { get; private set; }

    public string? LogoAlt { get; private set; }

    public void Editar(string nombre, string slug)
    {
        Nombre = nombre;
        Slug = slug;
    }

    public void CambiarOrden(int orden) => Orden = orden;

    /// <summary>Desactivar la oculta del sitio y de los selectores, sin quitarla de los productos (API-070).</summary>
    public void CambiarEstado(bool activa) => Activa = activa;
}
