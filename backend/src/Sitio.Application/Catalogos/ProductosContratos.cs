using FluentValidation;
using Sitio.Application.Common;
using Sitio.Application.Contenido;
using Sitio.Domain.Common;
using Sitio.Domain.Productos;

namespace Sitio.Application.Catalogos;

// ---------------- API-033: editar producto ----------------

/// <summary>
/// API-033: edición completa del producto (PUT). Lo vacío se guarda como <c>null</c>. Slug opcional:
/// si no llega se conserva el actual. <c>CategoriaIds</c> lleva al menos una e incluye a la principal;
/// <c>MarcaIds</c> va en el orden en que se muestran (la primera es la de la tarjeta).
/// </summary>
public sealed record EditarProducto(
    string? Nombre, string? Slug, string? CodigoBarras, string? DescripcionCorta, string? Descripcion,
    decimal? Precio, string? ClaveProdServ, Guid? UnidadMedidaId, string? ObjetoImpuesto, decimal? TasaIva, bool VenderEnLinea,
    IReadOnlyList<Guid>? CategoriaIds, Guid? CategoriaPrincipalId, IReadOnlyList<Guid>? MarcaIds);

public sealed class EditarProductoValidator : AbstractValidator<EditarProducto>
{
    /// <summary>numeric(12,2): hasta 10 enteros.</summary>
    public const decimal PrecioMaximo = 9_999_999_999.99m;

    private static readonly decimal[] Tasas = [0m, 0.08m, 0.16m];

    public EditarProductoValidator()
    {
        RuleFor(x => Normalizar.Texto(x.Nombre)).TextoObligatorio(1, Producto.NombreMaxLength).OverridePropertyName("nombre");
        RuleFor(x => Normalizar.Texto(x.Nombre))
            .Must(n => n is null || Texto.Slug(n).Length > 0).WithMessage("El nombre necesita al menos una letra o un número.")
            .OverridePropertyName("nombre");
        RuleFor(x => Normalizar.Texto(x.Slug)).Slug(Producto.SlugMaxLength).OverridePropertyName("slug");
        RuleFor(x => Normalizar.Texto(x.CodigoBarras))
            .Must(c => c is null || CodigoDeBarras.EsValido(c))
            .WithMessage("El código de barras debe ser EAN-8, UPC-A o EAN-13 (8, 12 o 13 dígitos) con dígito verificador válido.")
            .OverridePropertyName("codigoBarras");
        RuleFor(x => Normalizar.Texto(x.DescripcionCorta)).TextoOpcional(Producto.DescripcionCortaMaxLength).OverridePropertyName("descripcionCorta");
        RuleFor(x => Normalizar.Texto(x.Descripcion)).TextoOpcional(Producto.DescripcionMaxLength).OverridePropertyName("descripcion");
        RuleFor(x => x.Precio)
            .Must(p => p is null || (p > 0 && p <= PrecioMaximo && decimal.Round(p.Value, 2) == p))
            .WithMessage("El precio (con IVA) debe ser mayor que 0 y con máximo 2 decimales.");
        RuleFor(x => Normalizar.Texto(x.ClaveProdServ))
            .Matches("^[0-9]{8}$").WithMessage("La clave producto/servicio tiene 8 dígitos.")
            .NotEqual(Producto.ClaveProdServReservada).WithMessage("La clave 01010101 no se usa en productos.")
            .OverridePropertyName("claveProdServ");
        RuleFor(x => Normalizar.Texto(x.ObjetoImpuesto))
            .Must(o => o is null or "01" or "02" or "03").WithMessage("Usa 01, 02 o 03 (c_ObjetoImp).")
            .OverridePropertyName("objetoImpuesto");
        RuleFor(x => x.TasaIva)
            .Must(t => t is null || Tasas.Contains(t.Value)).WithMessage("Usa 0.16, 0.08 o 0; vacío = exento.");
        RuleFor(x => x.TasaIva)
            .Null().When(x => Normalizar.Texto(x.ObjetoImpuesto) == "01")
            .WithMessage("Con objeto de impuesto 01 no lleva tasa de IVA.");
        RuleFor(x => x.CategoriaIds)
            .NotEmpty().WithMessage("Elige al menos una categoría.")
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count).WithMessage("Hay categorías repetidas.");
        RuleFor(x => x.CategoriaPrincipalId)
            .NotNull().WithMessage("Elige la categoría principal.")
            .Must((cmd, id) => id is null || cmd.CategoriaIds is null || cmd.CategoriaIds.Contains(id.Value))
            .WithMessage("La categoría principal debe estar entre las categorías del producto.");
        RuleFor(x => x.MarcaIds)
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count).WithMessage("Hay marcas repetidas.");
    }
}

// ---------------- API-033/API-037: respuestas ----------------

public sealed record CategoriaDeProducto(Guid Id, string Nombre, bool EsPrincipal, bool Activa);

public sealed record MarcaDeProducto(Guid Id, string Nombre, int Orden, bool Activa);

public sealed record ImagenDeProducto(Guid Id, string ImagenClave, string TextoAlternativo, int Orden, bool EsPrincipal, int Ancho, int Alto);

/// <summary>
/// API-033: detalle del producto. <c>Faltantes</c> son los campos que impiden publicarlo (API-034);
/// vacío = completo.
/// </summary>
public sealed record ProductoDetalle(
    Guid Id, string Sku, string? CodigoBarras, string Nombre, string Slug, string Estado,
    string? DescripcionCorta, string? Descripcion, decimal? Precio, string? ClaveProdServ, Guid? UnidadMedidaId,
    string? ObjetoImpuesto, decimal? TasaIva, bool VenderEnLinea, DateTime? PublishedAt,
    IReadOnlyList<CategoriaDeProducto> Categorias, IReadOnlyList<MarcaDeProducto> Marcas, IReadOnlyList<ImagenDeProducto> Imagenes,
    IReadOnlyList<string> Faltantes, Modificacion Modificado);

/// <summary>
/// API-037: renglón de la lista. <c>Disponible</c> es la suma (físico − apartado) de los almacenes que
/// ve el usuario: su sucursal, o todas para el Administrador.
/// </summary>
public sealed record ProductoResumen(
    Guid Id, string Sku, string? CodigoBarras, string Nombre, string Estado, decimal? Precio, string? ImagenPrincipal,
    Guid? CategoriaPrincipalId, string? CategoriaPrincipal, decimal Disponible, IReadOnlyList<string> Faltantes, DateTime UpdatedAt);
