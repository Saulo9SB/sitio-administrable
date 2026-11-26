using Sitio.Domain.Common;

namespace Sitio.Domain.Productos;

public enum EstadoProducto { Borrador, Publicado, Inactivo }

/// <summary>
/// Producto del catálogo (DB-020). Se da de alta como borrador con solo el nombre (RN-PR01);
/// la BD exige el resto de datos al publicar (DB-021). Categorías, marcas e imágenes van en
/// tablas propias (DB-050, DB-051, DB-022).
/// </summary>
[Auditado]
public sealed class Producto : AuditableEntity
{
    public const int NombreMaxLength = 120;
    public const int SlugMaxLength = 120;
    public const int DescripcionCortaMaxLength = 160;
    public const int DescripcionMaxLength = 5000;

    /// <summary><c>P-</c> + 6 dígitos.</summary>
    public const int SkuLength = 8;

    /// <summary>La clave SAT "No existe en el catálogo": el SAT la reserva y no se usa en productos.</summary>
    public const string ClaveProdServReservada = "01010101";

    public Producto(string nombre, string slug)
    {
        Nombre = nombre;
        Slug = slug;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>Lo asigna la BD con la secuencia <c>sku_seq</c> al insertar (RN-PR05); no se edita.</summary>
    public string Sku { get; private set; } = null!;

    public string? CodigoBarras { get; private set; }

    public string Nombre { get; private set; }

    public string Slug { get; private set; }

    public EstadoProducto Estado { get; private set; } = EstadoProducto.Borrador;

    public string? DescripcionCorta { get; private set; }

    public string? Descripcion { get; private set; }

    /// <summary>Precio con IVA incluido, como lo ve el cliente (RN-PR07).</summary>
    public decimal? Precio { get; private set; }

    public string? ClaveProdServ { get; private set; }

    public Guid? UnidadMedidaId { get; private set; }

    /// <summary>SAT <c>c_ObjetoImp</c>: 01, 02 o 03.</summary>
    public string? ObjetoImpuesto { get; private set; }

    /// <summary>0.16, 0.08 o 0; <c>null</c> = exento.</summary>
    public decimal? TasaIva { get; private set; }

    public bool VenderEnLinea { get; private set; }

    public DateTime? PublishedAt { get; private set; }

    /// <summary>
    /// API-033: datos ya limpios y validados. No cambia el estado: si el producto está publicado,
    /// el endpoint revisa antes que siga completo (RN-PR04).
    /// </summary>
    public void Editar(string nombre, string slug, string? codigoBarras, string? descripcionCorta, string? descripcion,
        decimal? precio, string? claveProdServ, Guid? unidadMedidaId, string? objetoImpuesto, decimal? tasaIva, bool venderEnLinea)
    {
        Nombre = nombre;
        Slug = slug;
        CodigoBarras = codigoBarras;
        DescripcionCorta = descripcionCorta;
        Descripcion = descripcion;
        Precio = precio;
        ClaveProdServ = claveProdServ;
        UnidadMedidaId = unidadMedidaId;
        ObjetoImpuesto = objetoImpuesto;
        TasaIva = tasaIva;
        VenderEnLinea = venderEnLinea;
    }

    /// <summary>
    /// API-031: datos SAT que la categoría principal aplica en bloque. Con objeto de impuesto 01 la
    /// tasa queda vacía (no lleva IVA). Si el producto está publicado, la BD impide que quede incompleto.
    /// </summary>
    public void AplicarDatosSat(string? claveProdServ, string? objetoImpuesto, decimal? tasaIva)
    {
        ClaveProdServ = claveProdServ;
        ObjetoImpuesto = objetoImpuesto;
        TasaIva = objetoImpuesto == "01" ? null : tasaIva;
    }

    /// <summary>
    /// API-034/API-035: pasa a publicado (el endpoint ya revisó que esté completo). La fecha de la
    /// primera publicación se conserva al reactivar.
    /// </summary>
    public void Publicar(DateTime ahoraUtc)
    {
        Estado = EstadoProducto.Publicado;
        PublishedAt ??= ahoraUtc;
    }

    /// <summary>API-035: deja de verse y venderse; los pedidos anteriores no cambian.</summary>
    public void Desactivar() => Estado = EstadoProducto.Inactivo;
}
