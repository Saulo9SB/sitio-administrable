using FluentValidation;
using Sitio.Application.Common;
using Sitio.Application.Contenido;
using Sitio.Domain.Empresas;

namespace Sitio.Application.Empresas;

// ---------------- API-009: Empresa ----------------

public sealed record EmpresaResponse(
    Guid Id, string Abreviatura, string RazonSocial, string? NombreComercial, string TipoPersona, string Rfc,
    string RegimenFiscal, Guid? RegimenCapitalId, string UsoCfdi, string CodigoPostalFiscal,
    string? LogoClave, string? LogoAlt, bool Activa, Modificacion Modificado);

/// <summary>
/// RFC, abreviatura y razón social se guardan en mayúsculas. Si es persona física, el régimen
/// capital se ignora (se borra). La compatibilidad con los catálogos SAT la revisa el endpoint.
/// </summary>
public sealed record GuardarEmpresa(
    string? Abreviatura, string? RazonSocial, string? NombreComercial, string? TipoPersona, string? Rfc,
    string? RegimenFiscal, Guid? RegimenCapitalId, string? UsoCfdi, string? CodigoPostalFiscal);

public static class TiposPersona
{
    public const string Fisica = "fisica";
    public const string Moral = "moral";

    public static TipoPersona? Parse(string? valor) => Normalizar.Texto(valor)?.ToLowerInvariant() switch
    {
        Fisica => TipoPersona.Fisica,
        Moral => TipoPersona.Moral,
        _ => null,
    };

    public static string Texto(TipoPersona tipo) => tipo == TipoPersona.Moral ? Moral : Fisica;
}

public sealed class GuardarEmpresaValidator : AbstractValidator<GuardarEmpresa>
{
    public GuardarEmpresaValidator()
    {
        RuleFor(x => Normalizar.Mayusculas(x.Abreviatura))
            .NotEmpty().WithMessage("Es obligatorio.")
            .Matches($"^[A-Z0-9]{{1,{Empresa.AbreviaturaMaxLength}}}$").WithMessage("Hasta 10 letras mayúsculas o números (ej. FERRLEON).")
            .OverridePropertyName("abreviatura");
        RuleFor(x => Normalizar.Mayusculas(x.RazonSocial)).TextoObligatorio(1, Empresa.RazonSocialMaxLength).OverridePropertyName("razonSocial");
        RuleFor(x => Normalizar.Texto(x.NombreComercial)).TextoOpcional(Empresa.NombreComercialMaxLength).OverridePropertyName("nombreComercial");
        RuleFor(x => TiposPersona.Parse(x.TipoPersona))
            .NotNull().WithMessage("Elige persona física o moral.")
            .OverridePropertyName("tipoPersona");
        RuleFor(x => Normalizar.Mayusculas(x.Rfc))
            .NotEmpty().WithMessage("Es obligatorio.")
            .Matches(Empresa.RfcPattern).WithMessage("El RFC no tiene un formato válido.")
            .OverridePropertyName("rfc");
        RuleFor(x => Normalizar.Mayusculas(x.Rfc))
            .Must((e, rfc) => rfc is null || TiposPersona.Parse(e.TipoPersona) is not { } tipo
                || rfc.Length == (tipo == TipoPersona.Moral ? Empresa.RfcMoralLength : Empresa.RfcFisicaLength))
            .WithMessage(e => TiposPersona.Parse(e.TipoPersona) == TipoPersona.Moral
                ? "Una persona moral tiene RFC de 12 caracteres." : "Una persona física tiene RFC de 13 caracteres.")
            .OverridePropertyName("rfc");
        RuleFor(x => Normalizar.Texto(x.RegimenFiscal)).NotEmpty().WithMessage("Es obligatorio.").OverridePropertyName("regimenFiscal");
        RuleFor(x => Normalizar.Mayusculas(x.UsoCfdi)).NotEmpty().WithMessage("Es obligatorio.").OverridePropertyName("usoCfdi");
        RuleFor(x => x.RegimenCapitalId)
            .NotNull().When(x => TiposPersona.Parse(x.TipoPersona) == TipoPersona.Moral)
            .WithMessage("Una persona moral necesita su régimen capital.");
        RuleFor(x => Normalizar.Digitos(x.CodigoPostalFiscal))
            .NotEmpty().WithMessage("Es obligatorio.")
            .Matches("^[0-9]{5}$").WithMessage("El código postal tiene 5 dígitos.")
            .OverridePropertyName("codigoPostalFiscal");
    }
}

// ---------------- API-012: Sucursal ----------------

public sealed record AlmacenResponse(Guid Id, string Codigo, string Nombre, bool EsPrincipal, bool Activo);

public sealed record SucursalResponse(
    Guid Id, Guid EmpresaId, string Abreviatura, string Nombre, string? Direccion, string? Telefono, string? Horario,
    string? MapaUrl, string? CodigoPostal, Guid? EncargadoId, bool Activa, IReadOnlyList<AlmacenResponse> Almacenes, Modificacion Modificado);

public sealed record GuardarSucursal(
    string? Abreviatura, string? Nombre, string? Direccion, string? Telefono, string? Horario,
    string? MapaUrl, string? CodigoPostal, Guid? EncargadoId);

public sealed class GuardarSucursalValidator : AbstractValidator<GuardarSucursal>
{
    public GuardarSucursalValidator()
    {
        RuleFor(x => Normalizar.Mayusculas(x.Abreviatura))
            .NotEmpty().WithMessage("Es obligatorio.")
            .Matches($"^[A-Z0-9]{{1,{Sucursal.AbreviaturaMaxLength}}}$").WithMessage("Hasta 10 letras mayúsculas o números (ej. CENTRO).")
            .OverridePropertyName("abreviatura");
        RuleFor(x => Normalizar.Texto(x.Nombre)).TextoObligatorio(1, Sucursal.NombreMaxLength).OverridePropertyName("nombre");
        RuleFor(x => Normalizar.Texto(x.Direccion)).TextoOpcional(Sucursal.DireccionMaxLength).OverridePropertyName("direccion");
        RuleFor(x => Normalizar.Digitos(x.Telefono)).Matches("^[0-9]{10}$").WithMessage("El teléfono debe tener 10 dígitos.").OverridePropertyName("telefono");
        RuleFor(x => Normalizar.Texto(x.Horario)).TextoOpcional(Sucursal.HorarioMaxLength).OverridePropertyName("horario");
        RuleFor(x => Normalizar.Texto(x.MapaUrl)).UrlHttps(Sucursal.MapaUrlMaxLength).OverridePropertyName("mapaUrl");
        RuleFor(x => Normalizar.Digitos(x.CodigoPostal)).Matches("^[0-9]{5}$").WithMessage("El código postal tiene 5 dígitos.").OverridePropertyName("codigoPostal");
        // D-24: el encargado es un usuario del admin asignado a la sucursal. Los usuarios llegan
        // con DB-016/SEC-001; mientras no existan, no se puede asignar ninguno.
        RuleFor(x => x.EncargadoId).Null().WithMessage("Aún no hay usuarios del admin para asignar como encargado.");
    }
}

public sealed record GuardarAlmacen(string? Codigo, string? Nombre);

public sealed class GuardarAlmacenValidator : AbstractValidator<GuardarAlmacen>
{
    public GuardarAlmacenValidator()
    {
        RuleFor(x => Normalizar.Mayusculas(x.Codigo))
            .NotEmpty().WithMessage("Es obligatorio.")
            .Matches($"^[A-Z0-9]{{1,{Almacen.CodigoMaxLength}}}$").WithMessage("Hasta 10 letras mayúsculas o números (ej. A02).")
            .NotEqual(Almacen.CodigoPrincipal).WithMessage("A01 está reservado al almacén principal.")
            .OverridePropertyName("codigo");
        RuleFor(x => Normalizar.Texto(x.Nombre)).TextoObligatorio(1, Almacen.NombreMaxLength).OverridePropertyName("nombre");
    }
}

public sealed record RenombrarAlmacen(string? Nombre);

public sealed class RenombrarAlmacenValidator : AbstractValidator<RenombrarAlmacen>
{
    public RenombrarAlmacenValidator() =>
        RuleFor(x => Normalizar.Texto(x.Nombre)).TextoObligatorio(1, Almacen.NombreMaxLength).OverridePropertyName("nombre");
}
