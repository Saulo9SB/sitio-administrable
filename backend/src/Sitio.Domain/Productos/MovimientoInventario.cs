namespace Sitio.Domain.Productos;

/// <summary>Tipos de movimiento (D-42): entradas y ajustes cambian lo físico; reservas y liberaciones, lo apartado.</summary>
public enum TipoMovimiento { Entrada, Ajuste, Reserva, Liberacion, Venta, Entrega }

/// <summary>
/// Movimiento de inventario (DB-024): la historia completa de cada existencia. Solo se agregan
/// renglones; ni la API ni nadie los edita o borra (trigger + privilegios). Las cantidades son
/// positivas salvo en un ajuste, que puede restar.
/// </summary>
public sealed class MovimientoInventario
{
    public const int MotivoMaxLength = 200;
    public const int UsuarioMaxLength = 100;

    public MovimientoInventario(Guid sucursalId, Guid almacenId, Guid productoId, TipoMovimiento tipo, decimal cantidad,
        string? motivo, string usuario, Guid? pedidoId, DateTime ocurridoAt)
    {
        SucursalId = sucursalId;
        AlmacenId = almacenId;
        ProductoId = productoId;
        Tipo = tipo;
        Cantidad = cantidad;
        Motivo = motivo;
        Usuario = usuario;
        PedidoId = pedidoId;
        OcurridoAt = ocurridoAt;
    }

    public long Id { get; private set; }

    public Guid SucursalId { get; private set; }

    public Guid AlmacenId { get; private set; }

    public Guid ProductoId { get; private set; }

    public TipoMovimiento Tipo { get; private set; }

    public decimal Cantidad { get; private set; }

    /// <summary>Obligatorio en un ajuste (por qué cambió lo físico).</summary>
    public string? Motivo { get; private set; }

    public string Usuario { get; private set; }

    /// <summary>Pedido que originó la reserva, liberación, venta o entrega (la FK llega con la tabla de pedidos).</summary>
    public Guid? PedidoId { get; private set; }

    public DateTime OcurridoAt { get; private set; }
}
