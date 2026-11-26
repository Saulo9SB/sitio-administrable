using Sitio.Domain.Common;

namespace Sitio.Domain.Tienda;

/// <summary>
/// API-054: transiciones permitidas del estado de entrega (D-21).
/// <code>
/// nuevo → en_preparacion → listo_para_recoger (recoger)  → entregado
///                        → en_camino          (domicilio) → entregado
/// </code>
/// Cancelar tiene su propio endpoint (API-056). Entregado y cancelado son finales.
/// </summary>
public static class MaquinaEntrega
{
    public static bool EsFinal(EstadoEntrega estado) => estado is EstadoEntrega.Entregado or EstadoEntrega.Cancelado;

    /// <summary>¿Se puede pasar de <paramref name="actual"/> a <paramref name="nuevo"/> con este tipo de entrega?</summary>
    public static bool Permitida(EstadoEntrega actual, EstadoEntrega nuevo, TipoEntrega tipo) => (actual, nuevo) switch
    {
        (EstadoEntrega.Nuevo, EstadoEntrega.EnPreparacion) => true,
        (EstadoEntrega.EnPreparacion, EstadoEntrega.ListoParaRecoger) => tipo == TipoEntrega.Recoger,
        (EstadoEntrega.EnPreparacion, EstadoEntrega.EnCamino) => tipo == TipoEntrega.Domicilio,
        (EstadoEntrega.ListoParaRecoger, EstadoEntrega.Entregado) => tipo == TipoEntrega.Recoger,
        (EstadoEntrega.EnCamino, EstadoEntrega.Entregado) => tipo == TipoEntrega.Domicilio,
        _ => false,
    };

    /// <summary>
    /// Valida el cambio. Entregar exige la venta convertida (pagado) o una excepción administrativa
    /// con motivo. Lanza <see cref="BusinessRuleException"/> (409) si no procede.
    /// </summary>
    public static void Validar(EstadoEntrega actual, EstadoEntrega nuevo, TipoEntrega tipo, bool ventaConvertida, string? motivoExcepcion)
    {
        if (EsFinal(actual))
        {
            throw new BusinessRuleException("ESTADO_FINAL", "El pedido ya está entregado o cancelado; su entrega no cambia.");
        }

        if (nuevo == EstadoEntrega.Cancelado)
        {
            throw new BusinessRuleException("transicion_invalida", "Para cancelar usa la acción Cancelar pedido (pide motivo).");
        }

        if (!Permitida(actual, nuevo, tipo))
        {
            throw new BusinessRuleException("transicion_invalida",
                "Ese cambio de entrega no está permitido. Orden: nuevo, en preparación, listo para recoger o en camino, entregado.");
        }

        if (nuevo == EstadoEntrega.Entregado && !ventaConvertida && string.IsNullOrWhiteSpace(motivoExcepcion))
        {
            throw new BusinessRuleException("pago_pendiente",
                "El pedido no está pagado. Registra el pago o entrega como excepción administrativa con motivo.");
        }
    }
}
