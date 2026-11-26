using Sitio.Domain.Common;

namespace Sitio.Domain.Productos;

/// <summary>
/// Imagen de un producto (DB-022): hasta <see cref="MaxPorProducto"/>, una principal. La principal
/// es la de la tarjeta del catálogo; las demás se muestran en el detalle en su orden.
/// </summary>
public sealed class ProductoImagen : AuditableEntity
{
    public const int MaxPorProducto = 5;

    public ProductoImagen(Guid productoId, string imagenClave, string textoAlternativo, int orden, bool esPrincipal, int ancho, int alto)
    {
        ProductoId = productoId;
        ImagenClave = imagenClave;
        TextoAlternativo = textoAlternativo;
        Orden = orden;
        EsPrincipal = esPrincipal;
        Ancho = ancho;
        Alto = alto;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid ProductoId { get; private set; }

    public string ImagenClave { get; private set; }

    public string TextoAlternativo { get; private set; }

    /// <summary>Posición en la galería (1, 2, 3…), única por producto.</summary>
    public int Orden { get; private set; }

    public bool EsPrincipal { get; private set; }

    /// <summary>Dimensiones del original en píxeles, para reservar espacio (CLS).</summary>
    public int Ancho { get; private set; }

    public int Alto { get; private set; }

    /// <summary>API-036: texto alternativo ya limpio y validado.</summary>
    public void CambiarTextoAlternativo(string texto) => TextoAlternativo = texto;

    public void MarcarPrincipal(bool principal) => EsPrincipal = principal;

    public void CambiarOrden(int orden) => Orden = orden;

    /// <summary>API-036: nuevo archivo para la misma posición; el anterior se borra tras guardar (API-018).</summary>
    public void ReemplazarArchivo(string imagenClave, int ancho, int alto)
    {
        ImagenClave = imagenClave;
        Ancho = ancho;
        Alto = alto;
    }
}

/// <summary>
/// Categoría de un producto (DB-050, D-54): un producto tiene una o varias, con exactamente una
/// principal. La principal sugiere los datos SAT (D-38) y define la ruta de navegación.
/// </summary>
public sealed class ProductoCategoria
{
    public ProductoCategoria(Guid productoId, Guid categoriaId, bool esPrincipal)
    {
        ProductoId = productoId;
        CategoriaId = categoriaId;
        EsPrincipal = esPrincipal;
    }

    public Guid ProductoId { get; private set; }

    public Guid CategoriaId { get; private set; }

    public bool EsPrincipal { get; private set; }

    /// <summary>API-033: cambiar la principal se hace en dos pasos (el índice único no admite dos).</summary>
    public void MarcarPrincipal(bool principal) => EsPrincipal = principal;
}

/// <summary>
/// Marca de un producto (DB-051, D-54): cero, una o varias. La de menor orden es la que se
/// muestra en la tarjeta. La marca es opcional para publicar (confirmado por el negocio).
/// </summary>
public sealed class ProductoMarca
{
    public ProductoMarca(Guid productoId, Guid marcaId, int orden)
    {
        ProductoId = productoId;
        MarcaId = marcaId;
        Orden = orden;
    }

    public Guid ProductoId { get; private set; }

    public Guid MarcaId { get; private set; }

    /// <summary>Posición (1, 2, 3…), única por producto.</summary>
    public int Orden { get; private set; }

    /// <summary>API-033: el orden de la lista recibida (la primera es la de la tarjeta).</summary>
    public void CambiarOrden(int orden) => Orden = orden;
}
