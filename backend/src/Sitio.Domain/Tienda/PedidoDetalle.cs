namespace Sitio.Domain.Tienda;

/// <summary>
/// Línea de pedido (DB-030). Guarda copias inmutables del producto al momento de pedir (RN-C15):
/// nombre, SKU, unidad, clave SAT, precio y cantidad. Un trigger impide cambiarlas después.
/// </summary>
public sealed class LineaPedido
{
    public const int NombreMaxLength = 200;

    private LineaPedido()
    {
        Nombre = null!;
        Sku = null!;
        Unidad = null!;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid PedidoId { get; private set; }

    public Guid ProductoId { get; private set; }

    public string Nombre { get; private set; }

    public string Sku { get; private set; }

    /// <summary>Abreviatura de la unidad (pza, m, kg).</summary>
    public string Unidad { get; private set; }

    public string? ClaveProdServ { get; private set; }

    public decimal PrecioUnitario { get; private set; }

    public decimal Cantidad { get; private set; }

    public decimal Subtotal { get; private set; }
}

/// <summary>De qué almacén sale cada parte de una línea (DB-030, D-29: primero el A01).</summary>
public sealed class LineaSuministro
{
    private LineaSuministro()
    {
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid LineaId { get; private set; }

    public Guid AlmacenId { get; private set; }

    public decimal Cantidad { get; private set; }
}

public enum ProveedorPago { MercadoPago, Manual }

public enum EstadoMovimientoPago { Aprobado, Pendiente, Rechazado, Cancelado }

/// <summary>
/// Pago de un pedido (DB-031): Mercado Pago (con su id, único: RN-C10, el webhook puede llegar
/// dos veces) o manual (efectivo, SPEI) registrado por un usuario del admin.
/// </summary>
public sealed class Pago
{
    public const int ReferenciaMaxLength = 100;
    public const int ProveedorIdMaxLength = 100;

    private Pago()
    {
        Usuario = null!;
    }

    /// <summary>API-053: pago manual aprobado (efectivo o SPEI) capturado por un usuario del admin.</summary>
    public static Pago Manual(Guid pedidoId, ClaveMetodoPago metodo, decimal monto, string? referencia, string usuario) => new()
    {
        PedidoId = pedidoId,
        Metodo = metodo,
        Proveedor = ProveedorPago.Manual,
        Estado = EstadoMovimientoPago.Aprobado,
        Monto = monto,
        Referencia = referencia,
        Usuario = usuario,
    };

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid PedidoId { get; private set; }

    public ClaveMetodoPago Metodo { get; private set; }

    public ProveedorPago Proveedor { get; private set; }

    public string? ProveedorPagoId { get; private set; }

    public EstadoMovimientoPago Estado { get; private set; }

    public decimal Monto { get; private set; }

    /// <summary>Clave de rastreo SPEI, folio del recibo…</summary>
    public string? Referencia { get; private set; }

    /// <summary>Respuesta completa del proveedor, en JSON.</summary>
    public string? Raw { get; private set; }

    /// <summary>Quién lo registró ("system" si fue el webhook).</summary>
    public string Usuario { get; private set; }

    public DateTime CreatedAt { get; private set; }
}

/// <summary>Reembolso de un pago (DB-031).</summary>
public sealed class Reembolso
{
    public const int MotivoMaxLength = 200;
    public const int ProveedorIdMaxLength = 100;

    private Reembolso()
    {
        Motivo = null!;
        Usuario = null!;
    }

    /// <summary>API-058: reembolso hecho fuera del sistema (Mercado Pago, efectivo, SPEI) y registrado aquí.</summary>
    public static Reembolso Registrar(Guid pagoId, decimal monto, string motivo, string? referencia, string usuario) => new()
    {
        PagoId = pagoId,
        Monto = monto,
        Motivo = motivo,
        ProveedorReembolsoId = referencia,
        Usuario = usuario,
    };

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid PagoId { get; private set; }

    public decimal Monto { get; private set; }

    public string Motivo { get; private set; }

    public string? ProveedorReembolsoId { get; private set; }

    public string Usuario { get; private set; }

    public DateTime CreatedAt { get; private set; }
}

/// <summary>
/// Historial del pedido (DB-032): los estados los escribe un trigger en cada cambio; el cambio de
/// cliente (API-065) lo registra la API.
/// </summary>
public sealed class HistorialPedido
{
    public const string CampoCliente = "cliente";
    public const int ValorMaxLength = 150;

    private HistorialPedido()
    {
        Campo = null!;
        ValorNuevo = null!;
        Usuario = null!;
    }

    /// <summary>API-065: el pedido pasó de un cliente a otro (se guardan los nombres).</summary>
    public static HistorialPedido CambioCliente(Guid pedidoId, string? anterior, string nuevo, string? motivo, string usuario) => new()
    {
        PedidoId = pedidoId,
        Campo = CampoCliente,
        ValorAnterior = anterior,
        ValorNuevo = nuevo,
        Motivo = motivo,
        Usuario = usuario,
    };

    public long Id { get; private set; }

    public Guid PedidoId { get; private set; }

    /// <summary><c>estado_pago</c>, <c>estado_entrega</c> o <c>cliente</c>.</summary>
    public string Campo { get; private set; }

    public string? ValorAnterior { get; private set; }

    public string ValorNuevo { get; private set; }

    public string? Motivo { get; private set; }

    public string Usuario { get; private set; }

    public DateTime OcurridoAt { get; private set; }
}
