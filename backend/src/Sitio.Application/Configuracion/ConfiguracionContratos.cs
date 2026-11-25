using FluentValidation;
using Sitio.Application.Common;
using Sitio.Application.Contenido;
using Sitio.Domain.Common;
using Sitio.Domain.Tienda;

namespace Sitio.Application.Configuracion;

// ---------------- API-068: Tema ----------------

public sealed record PaletaResponse(Guid Id, string Clave, string Nombre, string ColorMarca, string ColorAcento, bool EsPredefinida);

/// <summary>Paleta elegida y colores efectivos (los personalizados si existen; si no, los de la paleta).</summary>
public sealed record TemaResponse(
    PaletaResponse Paleta, string ColorMarca, string ColorAcento, bool Personalizado,
    string? LogoClave, string? LogoAlt, Modificacion Modificado);

public sealed record ColoresPersonalizados(string? ColorMarca, string? ColorAcento);

/// <summary>Exactamente uno: <c>paletaId</c> (elige paleta y descarta lo personalizado) o <c>personalizada</c>.</summary>
public sealed record ActualizarTema(Guid? PaletaId, ColoresPersonalizados? Personalizada);

public sealed class ActualizarTemaValidator : AbstractValidator<ActualizarTema>
{
    public ActualizarTemaValidator()
    {
        RuleFor(x => x)
            .Must(t => (t.PaletaId is null) != (t.Personalizada is null))
            .WithMessage("Envía paletaId o personalizada, no los dos.")
            .OverridePropertyName("paletaId");
        When(x => x.Personalizada is not null, () =>
        {
            RuleFor(x => Normalizar.Color(x.Personalizada!.ColorMarca)).ColorHex().OverridePropertyName("personalizada.colorMarca");
            RuleFor(x => Normalizar.Color(x.Personalizada!.ColorAcento)).ColorHex().OverridePropertyName("personalizada.colorAcento");
        });
    }
}

// ---------------- API-047: Configuración de tienda ----------------

public sealed record DatosSpei(string? Banco, string? Titular, string? Clabe);

public sealed record MetodoPagoDto(string Clave, string Nombre, bool Activo, int? VencimientoMinutos);

public sealed record StoreSettingsResponse(
    bool TiendaAbierta, string? MensajeCerrada, DatosSpei? Spei, string? WhatsappPedidos,
    decimal UmbralPocasExistencias, int LimitePedidosPorIp, IReadOnlyList<MetodoPagoDto> MetodosPago, Modificacion Modificado);

public sealed record ConfigurarMetodoPago(string? Clave, bool Activo, int? VencimientoMinutos);

public sealed record ActualizarStoreSettings(
    bool TiendaAbierta, string? MensajeCerrada, DatosSpei? Spei, string? WhatsappPedidos,
    decimal UmbralPocasExistencias, int LimitePedidosPorIp, IReadOnlyList<ConfigurarMetodoPago>? MetodosPago);

/// <summary>Claves de método de pago como las ve el cliente HTTP y la BD (<c>efectivo_mostrador</c>).</summary>
public static class MetodosPago
{
    public static string Clave(ClaveMetodoPago clave) => clave switch
    {
        ClaveMetodoPago.Tarjeta => "tarjeta",
        ClaveMetodoPago.EfectivoMostrador => "efectivo_mostrador",
        ClaveMetodoPago.EfectivoDomicilio => "efectivo_domicilio",
        ClaveMetodoPago.Spei => "spei",
        _ => throw new ArgumentOutOfRangeException(nameof(clave)),
    };

    public static ClaveMetodoPago? Parse(string? clave) =>
        Enum.GetValues<ClaveMetodoPago>().Cast<ClaveMetodoPago?>().FirstOrDefault(c => Clave(c!.Value) == clave);
}

public sealed class ActualizarStoreSettingsValidator : AbstractValidator<ActualizarStoreSettings>
{
    public ActualizarStoreSettingsValidator()
    {
        RuleFor(x => Normalizar.Texto(x.MensajeCerrada))
            .TextoOpcional(StoreSettings.MensajeCerradaMaxLength)
            .OverridePropertyName("mensajeCerrada");
        RuleFor(x => x.MensajeCerrada)
            .Must(m => Normalizar.Texto(m) is not null).When(x => !x.TiendaAbierta)
            .WithMessage("Con la tienda cerrada, escribe el mensaje que verán los clientes.");

        When(x => x.Spei is not null, () =>
        {
            RuleFor(x => Normalizar.Texto(x.Spei!.Banco)).TextoObligatorio(1, StoreSettings.SpeiBancoMaxLength).OverridePropertyName("spei.banco");
            RuleFor(x => Normalizar.Texto(x.Spei!.Titular)).TextoObligatorio(1, StoreSettings.SpeiTitularMaxLength).OverridePropertyName("spei.titular");
            RuleFor(x => Normalizar.Digitos(x.Spei!.Clabe))
                .Must(Clabe.EsValida).WithMessage("La CLABE debe tener 18 dígitos y un dígito de control válido.")
                .OverridePropertyName("spei.clabe");
        });

        RuleFor(x => Normalizar.Digitos(x.WhatsappPedidos))
            .Matches($"^[1-9][0-9]{{10,{StoreSettings.WhatsappMaxLength - 1}}}$")
            .WithMessage("El WhatsApp va con código de país: 11 a 15 dígitos (52 + 10 en México).")
            .OverridePropertyName("whatsappPedidos");
        RuleFor(x => x.UmbralPocasExistencias).GreaterThanOrEqualTo(0).WithMessage("No puede ser negativo.");
        RuleFor(x => x.LimitePedidosPorIp).InclusiveBetween(1, 1000).WithMessage("Entre 1 y 1000 pedidos por hora.");

        RuleFor(x => x.MetodosPago)
            .NotNull().WithMessage("Envía los cuatro métodos de pago.")
            .Must(m => m is null || (m.Count == 4 && m.Select(x => MetodosPago.Parse(x.Clave)).Where(c => c is not null).Distinct().Count() == 4))
            .WithMessage("Envía cada método una vez: tarjeta, efectivo_mostrador, efectivo_domicilio y spei.")
            .Must(m => m is null || m.Any(x => x.Activo)).WithMessage("Activa al menos un método de pago.");
        RuleFor(x => x.MetodosPago)
            .Must((s, m) => m is null || !m.Any(x => x.Activo && x.Clave == "spei") || s.Spei is not null)
            .WithMessage("Para activar SPEI captura banco, titular y CLABE.");
        RuleForEach(x => x.MetodosPago).ChildRules(metodo =>
        {
            metodo.RuleFor(m => m.VencimientoMinutos)
                .Null().When(m => m.Clave == "efectivo_domicilio")
                .WithMessage("El efectivo a domicilio no vence automáticamente.");
            metodo.RuleFor(m => m.VencimientoMinutos)
                .NotNull().WithMessage("Indica el vencimiento en minutos.")
                .InclusiveBetween(MetodoPago.VencimientoMinimoMinutos, MetodoPago.VencimientoMaximoMinutos)
                .WithMessage("Entre 5 minutos y 7 días (10080 minutos).")
                .When(m => m.Clave != "efectivo_domicilio");
        });
    }
}
