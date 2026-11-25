using FluentValidation;
using Sitio.Application.Common;
using Sitio.Application.Contenido;

namespace Sitio.Application.Catalogos;

// ---------------- API-030: Categorías ----------------

public sealed record CategoriaResponse(
    Guid Id, string Nombre, string Slug, int Orden, bool Activa, bool MostrarEnMenu,
    string? ClaveProdServSugerida, Guid? UnidadMedidaSugeridaId, string? ObjetoImpuestoSugerido, decimal? TasaIvaSugerida,
    Modificacion Modificado);

/// <summary>Datos SAT sugeridos (D-38): se copian al producto al elegir su categoría principal. Slug opcional: se genera del nombre.</summary>
public sealed record GuardarCategoria(
    string? Nombre, string? Slug, bool MostrarEnMenu, string? ClaveProdServSugerida, Guid? UnidadMedidaSugeridaId,
    string? ObjetoImpuestoSugerido, decimal? TasaIvaSugerida);

public sealed class GuardarCategoriaValidator : AbstractValidator<GuardarCategoria>
{
    public const int NombreMaxLength = 80;

    private static readonly decimal[] Tasas = [0m, 0.08m, 0.16m];

    public GuardarCategoriaValidator()
    {
        RuleFor(x => Normalizar.Texto(x.Nombre)).TextoObligatorio(1, NombreMaxLength).OverridePropertyName("nombre");
        RuleFor(x => Normalizar.Texto(x.Slug)).Slug(NombreMaxLength).OverridePropertyName("slug");
        RuleFor(x => Normalizar.Digitos(x.ClaveProdServSugerida))
            .Matches("^[0-9]{8}$").WithMessage("La clave producto/servicio tiene 8 dígitos.")
            .NotEqual("01010101").WithMessage("La clave 01010101 no se usa en productos.")
            .OverridePropertyName("claveProdServSugerida");
        RuleFor(x => Normalizar.Texto(x.ObjetoImpuestoSugerido))
            .Must(o => o is null or "01" or "02" or "03").WithMessage("Usa 01, 02 o 03 (c_ObjetoImp).")
            .OverridePropertyName("objetoImpuestoSugerido");
        RuleFor(x => x.TasaIvaSugerida)
            .Must(t => t is null || Tasas.Contains(t.Value)).WithMessage("Usa 0.16, 0.08 o 0; vacío = exento.");
        RuleFor(x => x.TasaIvaSugerida)
            .Null().When(x => Normalizar.Texto(x.ObjetoImpuestoSugerido) == "01")
            .WithMessage("Con objeto de impuesto 01 no lleva tasa de IVA.");
    }
}
