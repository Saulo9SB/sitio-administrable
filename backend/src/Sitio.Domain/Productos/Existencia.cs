using Sitio.Domain.Common;

namespace Sitio.Domain.Productos;

/// <summary>
/// Existencias de un producto en un almacén (DB-023, D-42): tres cantidades. <see cref="Stock"/>
/// es lo físico, <see cref="Reservado"/> lo apartado por pedidos sin cerrar y
/// <see cref="Disponible"/> = físico − reservado, lo que se puede vender.
/// </summary>
[Auditado]
public sealed class Existencia : AuditableEntity
{
    public Existencia(Guid productoId, Guid almacenId)
    {
        ProductoId = productoId;
        AlmacenId = almacenId;
    }

    public Guid ProductoId { get; private set; }

    public Guid AlmacenId { get; private set; }

    public decimal Stock { get; private set; }

    public decimal Reservado { get; private set; }

    /// <summary>Punto de reorden: al bajar de aquí se avisa (no bloquea ventas).</summary>
    public decimal Minimo { get; private set; }

    /// <summary>Lo que se puede vender. No se guarda: se calcula (también en la vista <c>v_existencia</c>).</summary>
    public decimal Disponible => Stock - Reservado;
}
