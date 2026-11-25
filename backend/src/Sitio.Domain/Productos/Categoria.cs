using Sitio.Domain.Common;

namespace Sitio.Domain.Productos;

/// <summary>Categoría del catálogo público y datos SAT sugeridos (DB-019, D-53/D-54).</summary>
[Auditado]
public sealed class Categoria : AuditableEntity
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string Nombre { get; private set; }
    public string Slug { get; private set; }
    public int Orden { get; private set; }
    public bool Activa { get; private set; } = true;
    public bool MostrarEnMenu { get; private set; }
    public string? ClaveProdServSugerida { get; private set; }
    public Guid? UnidadMedidaSugeridaId { get; private set; }
    public string? ObjetoImpuestoSugerido { get; private set; }
    public decimal? TasaIvaSugerida { get; private set; }

    public Categoria(string nombre, string slug, int orden, bool mostrarEnMenu = false,
        string? claveProdServSugerida = null, Guid? unidadMedidaSugeridaId = null,
        string? objetoImpuestoSugerido = null, decimal? tasaIvaSugerida = null)
    {
        Nombre = nombre;
        Slug = slug;
        Orden = orden;
        MostrarEnMenu = mostrarEnMenu;
        ClaveProdServSugerida = claveProdServSugerida;
        UnidadMedidaSugeridaId = unidadMedidaSugeridaId;
        ObjetoImpuestoSugerido = objetoImpuestoSugerido;
        TasaIvaSugerida = tasaIvaSugerida;
    }

    /// <summary>API-030: datos ya limpios y validados.</summary>
    public void Editar(string nombre, string slug, bool mostrarEnMenu, string? claveProdServSugerida,
        Guid? unidadMedidaSugeridaId, string? objetoImpuestoSugerido, decimal? tasaIvaSugerida)
    {
        Nombre = nombre;
        Slug = slug;
        MostrarEnMenu = mostrarEnMenu;
        ClaveProdServSugerida = claveProdServSugerida;
        UnidadMedidaSugeridaId = unidadMedidaSugeridaId;
        ObjetoImpuestoSugerido = objetoImpuestoSugerido;
        TasaIvaSugerida = tasaIvaSugerida;
    }

    public void CambiarOrden(int orden) => Orden = orden;

    /// <summary>Desactivar la quita también del menú (una categoría inactiva no se enlaza, D-53).</summary>
    public void CambiarEstado(bool activa)
    {
        Activa = activa;
        if (!activa)
        {
            MostrarEnMenu = false;
        }
    }
}
