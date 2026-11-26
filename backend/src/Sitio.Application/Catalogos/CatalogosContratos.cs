using FluentValidation;
using Sitio.Application.Common;
using Sitio.Application.Contenido;
using Sitio.Domain.Empresas;
using Sitio.Domain.Productos;

namespace Sitio.Application.Catalogos;

/// <summary>Activar o desactivar un registro de catálogo.</summary>
public sealed record CambiarEstado(bool Activo);

/// <summary>Nuevo orden: todos los ids del catálogo, en el orden deseado.</summary>
public sealed record Reordenar(IReadOnlyList<Guid>? Ids);

public sealed class ReordenarValidator : AbstractValidator<Reordenar>
{
    public ReordenarValidator()
    {
        RuleFor(x => x.Ids)
            .NotEmpty().WithMessage("Envía los ids en el orden deseado.")
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count).WithMessage("Hay ids repetidos.");
    }
}

// ---------------- API-070: Marcas ----------------

/// <summary><c>Productos</c>: cuántos productos tienen la marca; <c>ProductosPublicados</c>: de ellos, cuántos están publicados.</summary>
public sealed record MarcaResponse(
    Guid Id, string Nombre, string Slug, bool Activa, int Orden, string? LogoClave, string? LogoAlt,
    int Productos, int ProductosPublicados, Modificacion Modificado);

/// <summary>Si no llega slug, se genera del nombre ("Rosas del Bajío" → "rosas-del-bajio").</summary>
public sealed record GuardarMarca(string? Nombre, string? Slug);

public sealed class GuardarMarcaValidator : AbstractValidator<GuardarMarca>
{
    public GuardarMarcaValidator()
    {
        RuleFor(x => Normalizar.Texto(x.Nombre)).TextoObligatorio(1, Marca.NombreMaxLength).OverridePropertyName("nombre");
        RuleFor(x => Normalizar.Texto(x.Slug)).Slug(Marca.SlugMaxLength).OverridePropertyName("slug");
        RuleFor(x => x.Nombre)
            .Must(nombre => Normalizar.Texto(nombre) is not { } n || Domain.Common.Texto.Slug(n).Length > 0)
            .When(x => Normalizar.Texto(x.Slug) is null)
            .WithMessage("El nombre necesita al menos una letra o número para generar el slug.");
    }
}

// ---------------- API-011: Régimen capital ----------------

public sealed record RegimenCapitalResponse(Guid Id, string Abreviatura, string Descripcion, bool Activo, int Orden, Modificacion Modificado);

public sealed record GuardarRegimenCapital(string? Abreviatura, string? Descripcion, int? Orden);

public sealed class GuardarRegimenCapitalValidator : AbstractValidator<GuardarRegimenCapital>
{
    public GuardarRegimenCapitalValidator()
    {
        RuleFor(x => Normalizar.Texto(x.Abreviatura)).TextoObligatorio(1, RegimenCapital.AbreviaturaMaxLength).OverridePropertyName("abreviatura");
        RuleFor(x => Normalizar.Texto(x.Descripcion)).TextoObligatorio(1, RegimenCapital.DescripcionMaxLength).OverridePropertyName("descripcion");
        RuleFor(x => x.Orden).GreaterThanOrEqualTo(0).WithMessage("No puede ser negativo.");
    }
}

// ---------------- API-029: Unidades de medida ----------------

public sealed record UnidadMedidaResponse(
    Guid Id, string Clave, string Nombre, string Abreviatura, string? NombrePlural, string ClaveUnidadSat,
    bool AceptaDecimales, short Decimales, decimal CantidadMinima, decimal Incremento, bool Activa, Modificacion Modificado);

/// <summary>La clave (PZA, MT…) se fija al crear; en la edición se ignora.</summary>
public sealed record GuardarUnidadMedida(
    string? Clave, string? Nombre, string? Abreviatura, string? NombrePlural, string? ClaveUnidadSat,
    bool AceptaDecimales, short Decimales, decimal CantidadMinima, decimal Incremento);

public sealed class GuardarUnidadMedidaValidator : AbstractValidator<GuardarUnidadMedida>
{
    public GuardarUnidadMedidaValidator()
    {
        RuleFor(x => Normalizar.Mayusculas(x.Clave))
            .NotEmpty().WithMessage("Es obligatorio.")
            .Matches("^[A-Z0-9]{1,10}$").WithMessage("Hasta 10 letras mayúsculas o números (ej. PZA).").OverridePropertyName("clave");
        RuleFor(x => Normalizar.Texto(x.Nombre)).TextoObligatorio(1, 50).OverridePropertyName("nombre");
        RuleFor(x => Normalizar.Texto(x.Abreviatura)).TextoObligatorio(1, 10).OverridePropertyName("abreviatura");
        RuleFor(x => Normalizar.Texto(x.NombrePlural)).TextoOpcional(50).OverridePropertyName("nombrePlural");
        RuleFor(x => Normalizar.Mayusculas(x.ClaveUnidadSat))
            .NotEmpty().WithMessage("Es obligatorio.")
            .MaximumLength(3).WithMessage("La clave SAT tiene hasta 3 caracteres (ej. H87).").OverridePropertyName("claveUnidadSat");
        RuleFor(x => x.Decimales).InclusiveBetween((short)0, (short)3).WithMessage("Entre 0 y 3.");
        RuleFor(x => x.Decimales).Equal((short)0).When(x => !x.AceptaDecimales).WithMessage("Sin decimales, debe ser 0.");
        RuleFor(x => x.CantidadMinima).GreaterThan(0).WithMessage("Debe ser mayor que 0.");
        RuleFor(x => x.Incremento).GreaterThan(0).WithMessage("Debe ser mayor que 0.");
        RuleFor(x => x.CantidadMinima)
            .Must(EsEntero).When(x => !x.AceptaDecimales).WithMessage("Sin decimales, debe ser un número entero.");
        RuleFor(x => x.Incremento)
            .Must(EsEntero).When(x => !x.AceptaDecimales).WithMessage("Sin decimales, debe ser un número entero.");
        RuleFor(x => x.CantidadMinima)
            .Must((u, v) => Escala(v) <= u.Decimales).When(x => x.AceptaDecimales).WithMessage("Tiene más decimales de los permitidos.");
        RuleFor(x => x.Incremento)
            .Must((u, v) => Escala(v) <= u.Decimales).When(x => x.AceptaDecimales).WithMessage("Tiene más decimales de los permitidos.");
    }

    private static bool EsEntero(decimal valor) => valor == decimal.Truncate(valor);

    private static int Escala(decimal valor) => (valor / 1.0000000000000000000000000000m).Scale;
}
