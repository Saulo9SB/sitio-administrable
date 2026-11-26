using Sitio.Domain.Common;

namespace Sitio.Domain.Tienda;

/// <summary>Estado del pago (D-21), independiente del de la entrega.</summary>
public enum EstadoPago { Pendiente, Pagado, Vencido, PagadoTrasVencimiento, Reembolsado }

/// <summary>Estado de la entrega (D-21).</summary>
public enum EstadoEntrega { Nuevo, EnPreparacion, ListoParaRecoger, EnCamino, Entregado, Cancelado }

public enum TipoEntrega { Recoger, Domicilio }

/// <summary>
/// Pedido de la tienda (DB-029, doc 03 §12). Lo crea <c>fn_crear_pedido</c> (DB-035 a DB-039) en una
/// sola transacción; aquí se leen y se cambian sus estados. El <see cref="Token"/> es la única llave
/// pública (seguimiento sin login): aleatorio, ≥ 32 caracteres y único. Las copias (nombre,
/// teléfono, dirección y datos fiscales) guardan lo que capturó el cliente al pedir.
/// </summary>
[Auditado]
public sealed class Pedido : AuditableEntity
{
    public const int NombreMaxLength = 150;
    public const int CorreoMaxLength = 254;
    public const int NotasMaxLength = 500;
    public const int TokenMinLength = 32;
    public const int TokenMaxLength = 64;

    private Pedido()
    {
        ClienteNombre = null!;
        ClienteTelefono = null!;
        Token = null!;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>Consecutivo de <c>pedido_folio_seq</c>.</summary>
    public long Folio { get; private set; }

    /// <summary>"F-000123". Se calcula (el PostgreSQL 11 local no tiene columnas generadas).</summary>
    public string FolioTexto => Formatear(Folio);

    public static string Formatear(long folio) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"F-{folio:D6}");

    public string Token { get; private set; }

    public Guid SucursalId { get; private set; }

    /// <summary>Solo si pidió factura (D-34).</summary>
    public Guid? ClienteId { get; private set; }

    public string ClienteNombre { get; private set; }

    public string ClienteTelefono { get; private set; }

    public string? ClienteCorreo { get; private set; }

    public string? Notas { get; private set; }

    public TipoEntrega TipoEntrega { get; private set; }

    public Guid? ZonaEntregaId { get; private set; }

    /// <summary>Copia de la dirección de entrega (calle, número, colonia, CP, referencias) en JSON.</summary>
    public string? DireccionEntrega { get; private set; }

    public ClaveMetodoPago MetodoPago { get; private set; }

    public EstadoPago EstadoPago { get; private set; }

    public EstadoEntrega EstadoEntrega { get; private set; }

    public bool RequiereFactura { get; private set; }

    /// <summary>Copia de los datos fiscales capturados en la web, en JSON.</summary>
    public string? DatosFactura { get; private set; }

    public decimal Subtotal { get; private set; }

    public decimal Envio { get; private set; }

    public decimal Total { get; private set; }

    /// <summary>Vencimiento del apartado; null en efectivo a domicilio (nunca vence solo).</summary>
    public DateTime? ExpiresAt { get; private set; }

    public DateTime? PaidAt { get; private set; }
}
