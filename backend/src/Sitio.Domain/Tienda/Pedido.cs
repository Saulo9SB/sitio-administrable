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

    /// <summary>¿Cancelado con dinero cobrado? Queda pendiente de reembolso (API-056, API-058).</summary>
    public bool ReembolsoPendiente =>
        EstadoEntrega == EstadoEntrega.Cancelado && EstadoPago is EstadoPago.Pagado or EstadoPago.PagadoTrasVencimiento;

    /// <summary>
    /// API-053/API-055: pago manual (efectivo o SPEI). Solo un pedido pendiente y no cancelado; los
    /// pagos con tarjeta los registra Mercado Pago. La conversión de la reserva la hace la BD (DB-045).
    /// </summary>
    public void MarcarPagado(DateTime pagadoUtc)
    {
        if (MetodoPago == ClaveMetodoPago.Tarjeta)
        {
            throw new BusinessRuleException("pago_tarjeta", "Los pagos con tarjeta los registra Mercado Pago; no se capturan a mano.");
        }

        if (EstadoEntrega == EstadoEntrega.Cancelado)
        {
            throw new BusinessRuleException("pedido_cancelado", "El pedido está cancelado.");
        }

        if (EstadoPago != EstadoPago.Pendiente)
        {
            throw new BusinessRuleException("pedido_ya_pagado", EstadoPago == EstadoPago.Vencido
                ? "El pedido venció y su reserva se liberó; no se puede registrar el pago."
                : "El pedido ya tiene su pago registrado.");
        }

        EstadoPago = EstadoPago.Pagado;
        PaidAt = pagadoUtc;
    }

    /// <summary>API-054: cambia la entrega según <see cref="MaquinaEntrega"/>.</summary>
    public void CambiarEntrega(EstadoEntrega nuevo, bool ventaConvertida, string? motivoExcepcion)
    {
        MaquinaEntrega.Validar(EstadoEntrega, nuevo, TipoEntrega, ventaConvertida, motivoExcepcion);
        EstadoEntrega = nuevo;
    }

    /// <summary>API-056: cancelar es final; la segunda vez es un 409 (y no libera de nuevo).</summary>
    public void Cancelar()
    {
        if (EstadoEntrega == EstadoEntrega.Cancelado)
        {
            throw new BusinessRuleException("pedido_cancelado", "El pedido ya estaba cancelado.");
        }

        if (EstadoEntrega == EstadoEntrega.Entregado)
        {
            throw new BusinessRuleException("ESTADO_FINAL", "El pedido ya se entregó; no se puede cancelar.");
        }

        EstadoEntrega = EstadoEntrega.Cancelado;
    }

    /// <summary>¿Tiene dinero cobrado que se pueda reembolsar?</summary>
    public bool EstaPagado => EstadoPago is EstadoPago.Pagado or EstadoPago.PagadoTrasVencimiento;

    /// <summary>
    /// API-058: valida un reembolso. El total solo procede con el pedido cancelado o entregado
    /// (un pedido en curso se cancela primero); los parciales proceden mientras esté pagado.
    /// </summary>
    public void ValidarReembolso(bool total)
    {
        if (!EstaPagado)
        {
            throw new BusinessRuleException("pedido_no_pagado", EstadoPago == EstadoPago.Reembolsado
                ? "El pedido ya se reembolsó por completo."
                : "El pedido no tiene un pago que reembolsar.");
        }

        if (total && !MaquinaEntrega.EsFinal(EstadoEntrega))
        {
            throw new BusinessRuleException("cancelar_primero",
                "Para reembolsar todo, primero cancela el pedido (o atiende el pago tardío con la opción Reembolsar).");
        }
    }

    /// <summary>API-058: el pago quedó reembolsado por completo.</summary>
    public void MarcarReembolsado()
    {
        ValidarReembolso(total: true);
        EstadoPago = EstadoPago.Reembolsado;
    }

    /// <summary>
    /// API-057: el pago llegó después del vencimiento y se decide surtir; el pedido sigue como pagado
    /// normal (la reserva ya debe estar convertida en venta).
    /// </summary>
    public void SurtirPagoTardio()
    {
        ValidarPagoTardio();
        if (EstadoEntrega == EstadoEntrega.Cancelado)
        {
            throw new BusinessRuleException("pedido_cancelado", "El pedido está cancelado; solo procede reembolsar.");
        }

        EstadoPago = EstadoPago.Pagado;
    }

    /// <summary>API-057: solo un pedido pagado tras vencer espera la decisión surtir o reembolsar.</summary>
    public void ValidarPagoTardio()
    {
        if (EstadoPago != EstadoPago.PagadoTrasVencimiento)
        {
            throw new BusinessRuleException("no_es_pago_tardio", "El pedido no tiene un pago tardío por atender.");
        }
    }

    /// <summary>API-065: liga el pedido a un cliente del catálogo (activo).</summary>
    public void AsignarCliente(Guid clienteId, bool clienteActivo)
    {
        if (!clienteActivo)
        {
            throw new BusinessRuleException("cliente_inactivo", "El cliente está inactivo; reactívalo o elige otro.");
        }

        ClienteId = clienteId;
    }
}
