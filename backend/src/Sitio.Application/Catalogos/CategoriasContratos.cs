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

// ---------------- API-031: Aplicar datos SAT de la categoría a sus productos ----------------

/// <summary>API-031: campos SAT que la categoría puede aplicar a sus productos (nombres del JSON).</summary>
public static class CamposSat
{
    public const string ClaveProdServ = "claveProdServ";
    public const string ObjetoImpuesto = "objetoImpuesto";
    public const string TasaIva = "tasaIva";

    public static readonly IReadOnlyList<string> Todos = [ClaveProdServ, ObjetoImpuesto, TasaIva];
}

/// <summary>API-031: valores SAT que tenía la categoría antes del cambio. Tasa de IVA null = exento.</summary>
public sealed record DatosSatAnteriores(string? ClaveProdServ, string? ObjetoImpuesto, decimal? TasaIva);

/// <summary>
/// API-031: aplica los datos SAT actuales de la categoría a los productos que la tienen como principal
/// y cuyo valor sigue siendo el <see cref="Anterior"/> (los personalizados no se tocan). Sin
/// <see cref="Confirmar"/> solo devuelve la vista previa del conteo.
/// </summary>
public sealed record AplicarSatCategoria(IReadOnlyList<string>? Campos, DatosSatAnteriores? Anterior, bool Confirmar);

/// <summary>API-031: productos que cambian (o cambiarían, en la vista previa) por campo y en total.</summary>
public sealed record AplicarSatResultado(bool Aplicado, IReadOnlyDictionary<string, int> Productos, int Total);

public sealed class AplicarSatCategoriaValidator : AbstractValidator<AplicarSatCategoria>
{
    private static readonly decimal[] Tasas = [0m, 0.08m, 0.16m];

    public AplicarSatCategoriaValidator()
    {
        RuleFor(x => x.Campos)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Elige al menos un campo: claveProdServ, objetoImpuesto o tasaIva.")
            .Must(c => c!.All(CamposSat.Todos.Contains)).WithMessage("Usa claveProdServ, objetoImpuesto o tasaIva.")
            .Must(c => c!.Distinct().Count() == c!.Count).WithMessage("No repitas campos.")
            .OverridePropertyName("campos");
        RuleFor(x => x.Anterior).NotNull().WithMessage("Envía los valores anteriores de la categoría.").OverridePropertyName("anterior");
        When(x => x.Anterior is not null, () =>
        {
            RuleFor(x => Normalizar.Digitos(x.Anterior!.ClaveProdServ))
                .Matches("^[0-9]{8}$").WithMessage("La clave producto/servicio tiene 8 dígitos.")
                .OverridePropertyName("anterior.claveProdServ");
            RuleFor(x => Normalizar.Texto(x.Anterior!.ObjetoImpuesto))
                .Must(o => o is null or "01" or "02" or "03").WithMessage("Usa 01, 02 o 03 (c_ObjetoImp).")
                .OverridePropertyName("anterior.objetoImpuesto");
            RuleFor(x => x.Anterior!.TasaIva)
                .Must(t => t is null || Tasas.Contains(t.Value)).WithMessage("Usa 0.16, 0.08 o 0; vacío = exento.")
                .OverridePropertyName("anterior.tasaIva");
        });
    }
}
