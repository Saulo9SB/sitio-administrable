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
}
