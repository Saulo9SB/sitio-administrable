using Sitio.Domain.Common;
using Sitio.Domain.Tienda;

namespace Sitio.Domain.Tests;

/// <summary>API-057, API-058 y API-065: reglas del pedido para reembolsar, atender un pago tardío y cambiar de cliente.</summary>
public class PedidoTests
{
    private static Pedido Pedido(EstadoPago pago, EstadoEntrega entrega)
    {
        var pedido = (Pedido)Activator.CreateInstance(typeof(Pedido), nonPublic: true)!;
        typeof(Pedido).GetProperty(nameof(Tienda.Pedido.EstadoPago))!.SetValue(pedido, pago);
        typeof(Pedido).GetProperty(nameof(Tienda.Pedido.EstadoEntrega))!.SetValue(pedido, entrega);
        return pedido;
    }

    private static string Codigo(Action accion) => Assert.Throws<BusinessRuleException>(accion).Code;

    [Theory]
    [InlineData(EstadoPago.Pendiente)]
    [InlineData(EstadoPago.Vencido)]
    [InlineData(EstadoPago.Reembolsado)]
    public void Refund_needs_a_paid_order(EstadoPago estado) =>
        Assert.Equal("pedido_no_pagado", Codigo(() => Pedido(estado, EstadoEntrega.Cancelado).ValidarReembolso(total: false)));

    [Fact]
    public void Partial_refund_is_allowed_while_the_order_is_in_progress() =>
        Pedido(EstadoPago.Pagado, EstadoEntrega.EnPreparacion).ValidarReembolso(total: false);

    [Fact]
    public void Full_refund_of_an_order_in_progress_asks_to_cancel_first() =>
        Assert.Equal("cancelar_primero", Codigo(() => Pedido(EstadoPago.Pagado, EstadoEntrega.Nuevo).MarcarReembolsado()));

    [Theory]
    [InlineData(EstadoPago.Pagado, EstadoEntrega.Cancelado)]
    [InlineData(EstadoPago.PagadoTrasVencimiento, EstadoEntrega.Cancelado)]
    [InlineData(EstadoPago.Pagado, EstadoEntrega.Entregado)]
    public void Full_refund_marks_the_payment_refunded(EstadoPago pago, EstadoEntrega entrega)
    {
        var pedido = Pedido(pago, entrega);
        pedido.MarcarReembolsado();
        Assert.Equal(EstadoPago.Reembolsado, pedido.EstadoPago);
        Assert.False(pedido.ReembolsoPendiente);
    }

    [Fact]
    public void Late_payment_to_fulfill_leaves_the_order_paid()
    {
        var pedido = Pedido(EstadoPago.PagadoTrasVencimiento, EstadoEntrega.Nuevo);
        pedido.SurtirPagoTardio();
        Assert.Equal(EstadoPago.Pagado, pedido.EstadoPago);
    }

    [Theory]
    [InlineData(EstadoPago.Pagado)]
    [InlineData(EstadoPago.Pendiente)]
    [InlineData(EstadoPago.Reembolsado)]
    public void Only_a_late_payment_can_be_attended(EstadoPago estado) =>
        Assert.Equal("no_es_pago_tardio", Codigo(() => Pedido(estado, EstadoEntrega.Nuevo).SurtirPagoTardio()));

    [Fact]
    public void A_cancelled_late_payment_can_only_be_refunded() =>
        Assert.Equal("pedido_cancelado", Codigo(() => Pedido(EstadoPago.PagadoTrasVencimiento, EstadoEntrega.Cancelado).SurtirPagoTardio()));

    [Fact]
    public void Customer_must_be_active()
    {
        var pedido = Pedido(EstadoPago.Pendiente, EstadoEntrega.Nuevo);
        var cliente = Guid.NewGuid();
        Assert.Equal("cliente_inactivo", Codigo(() => pedido.AsignarCliente(cliente, clienteActivo: false)));
        Assert.Null(pedido.ClienteId);

        pedido.AsignarCliente(cliente, clienteActivo: true);
        Assert.Equal(cliente, pedido.ClienteId);
    }
}
