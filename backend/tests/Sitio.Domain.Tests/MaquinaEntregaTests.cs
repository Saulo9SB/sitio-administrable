using Sitio.Domain.Common;
using Sitio.Domain.Tienda;

namespace Sitio.Domain.Tests;

public class MaquinaEntregaTests
{
    [Theory]
    [InlineData(EstadoEntrega.Nuevo, EstadoEntrega.EnPreparacion, TipoEntrega.Recoger, true)]
    [InlineData(EstadoEntrega.Nuevo, EstadoEntrega.EnPreparacion, TipoEntrega.Domicilio, true)]
    [InlineData(EstadoEntrega.EnPreparacion, EstadoEntrega.ListoParaRecoger, TipoEntrega.Recoger, true)]
    [InlineData(EstadoEntrega.EnPreparacion, EstadoEntrega.ListoParaRecoger, TipoEntrega.Domicilio, false)]
    [InlineData(EstadoEntrega.EnPreparacion, EstadoEntrega.EnCamino, TipoEntrega.Domicilio, true)]
    [InlineData(EstadoEntrega.EnPreparacion, EstadoEntrega.EnCamino, TipoEntrega.Recoger, false)]
    [InlineData(EstadoEntrega.ListoParaRecoger, EstadoEntrega.Entregado, TipoEntrega.Recoger, true)]
    [InlineData(EstadoEntrega.EnCamino, EstadoEntrega.Entregado, TipoEntrega.Domicilio, true)]
    [InlineData(EstadoEntrega.Nuevo, EstadoEntrega.Entregado, TipoEntrega.Recoger, false)]           // no se salta pasos
    [InlineData(EstadoEntrega.EnPreparacion, EstadoEntrega.Nuevo, TipoEntrega.Recoger, false)]       // no retrocede
    [InlineData(EstadoEntrega.EnCamino, EstadoEntrega.EnPreparacion, TipoEntrega.Domicilio, false)]
    [InlineData(EstadoEntrega.Nuevo, EstadoEntrega.Cancelado, TipoEntrega.Recoger, false)]           // cancelar va por API-056
    public void Permitida_follows_the_delivery_order(EstadoEntrega actual, EstadoEntrega nuevo, TipoEntrega tipo, bool esperado) =>
        Assert.Equal(esperado, MaquinaEntrega.Permitida(actual, nuevo, tipo));

    [Theory]
    [InlineData(EstadoEntrega.Entregado)]
    [InlineData(EstadoEntrega.Cancelado)]
    public void Final_states_do_not_change(EstadoEntrega actual)
    {
        var ex = Assert.Throws<BusinessRuleException>(() =>
            MaquinaEntrega.Validar(actual, EstadoEntrega.EnPreparacion, TipoEntrega.Recoger, ventaConvertida: true, motivoExcepcion: null));
        Assert.Equal("ESTADO_FINAL", ex.Code);
    }

    [Fact]
    public void Invalid_transition_is_rejected()
    {
        var ex = Assert.Throws<BusinessRuleException>(() =>
            MaquinaEntrega.Validar(EstadoEntrega.Nuevo, EstadoEntrega.EnCamino, TipoEntrega.Domicilio, ventaConvertida: true, motivoExcepcion: null));
        Assert.Equal("transicion_invalida", ex.Code);
    }

    [Fact]
    public void Cancel_is_not_a_fulfillment_transition()
    {
        var ex = Assert.Throws<BusinessRuleException>(() =>
            MaquinaEntrega.Validar(EstadoEntrega.Nuevo, EstadoEntrega.Cancelado, TipoEntrega.Recoger, ventaConvertida: false, motivoExcepcion: "x"));
        Assert.Equal("transicion_invalida", ex.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Delivering_unpaid_without_reason_is_rejected(string? motivo)
    {
        var ex = Assert.Throws<BusinessRuleException>(() =>
            MaquinaEntrega.Validar(EstadoEntrega.ListoParaRecoger, EstadoEntrega.Entregado, TipoEntrega.Recoger, ventaConvertida: false, motivo));
        Assert.Equal("pago_pendiente", ex.Code);
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "Cliente de confianza, paga mañana")]
    public void Delivering_paid_or_with_reason_is_allowed(bool ventaConvertida, string? motivo) =>
        MaquinaEntrega.Validar(EstadoEntrega.EnCamino, EstadoEntrega.Entregado, TipoEntrega.Domicilio, ventaConvertida, motivo);
}
