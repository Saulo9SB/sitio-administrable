using Sitio.Domain.Common;

namespace Sitio.Domain.Tienda;

/// <summary>
/// Zona de entrega a domicilio de una sucursal (DB-027): costo de envío, compra mínima y los códigos
/// postales (y opcionalmente colonias) que cubre. El nombre no se repite dentro de la sucursal.
/// </summary>
[Auditado]
public sealed class ZonaEntrega : AuditableEntity
{
    public const int NombreMaxLength = 80;

    public ZonaEntrega(Guid sucursalId, string nombre, decimal costo, decimal minimoCompra)
    {
        SucursalId = sucursalId;
        Nombre = nombre;
        Costo = costo;
        MinimoCompra = minimoCompra;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid SucursalId { get; private set; }

    public string Nombre { get; private set; }

    /// <summary>Costo del envío en pesos, ≥ 0 (0 = envío gratis).</summary>
    public decimal Costo { get; private set; }

    /// <summary>Compra mínima para entregar en la zona, ≥ 0.</summary>
    public decimal MinimoCompra { get; private set; }

    public bool Activa { get; private set; } = true;

    public void Editar(string nombre, decimal costo, decimal minimoCompra)
    {
        Nombre = nombre;
        Costo = costo;
        MinimoCompra = minimoCompra;
    }

    public void CambiarEstado(bool activa) => Activa = activa;
}

/// <summary>Código postal que cubre una zona; sin colonia = todo el CP.</summary>
public sealed class ZonaEntregaCp
{
    public const int ColoniaMaxLength = 200;

    public ZonaEntregaCp(Guid zonaId, string cp, string? colonia)
    {
        ZonaId = zonaId;
        Cp = cp;
        Colonia = colonia;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid ZonaId { get; private set; }

    public string Cp { get; private set; }

    public string? Colonia { get; private set; }
}
