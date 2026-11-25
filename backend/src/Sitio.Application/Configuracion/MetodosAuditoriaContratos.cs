using FluentValidation;
using Sitio.Domain.Tienda;

namespace Sitio.Application.Configuracion;

// ---------------- API-048: Métodos de pago ----------------

/// <summary>Sin vencimiento se conserva el actual. El efectivo a domicilio nunca vence.</summary>
public sealed record ConfigurarMetodo(bool Activo, int? VencimientoMinutos);

public sealed class ConfigurarMetodoValidator : AbstractValidator<ConfigurarMetodo>
{
    public ConfigurarMetodoValidator()
    {
        RuleFor(x => x.VencimientoMinutos)
            .InclusiveBetween(MetodoPago.VencimientoMinimoMinutos, MetodoPago.VencimientoMaximoMinutos)
            .WithMessage("Entre 5 minutos y 7 días (10080 minutos).");
    }
}

// ---------------- API-067: Auditoría ----------------

public sealed record AuditoriaRenglon(
    long Id, string Entidad, string EntidadId, string Accion, string? Antes, string? Despues, string Usuario, DateTime OcurridoAt);

public sealed record Pagina<T>(IReadOnlyList<T> Items, int Total, int NumeroPagina, int Tamano);

public static class Paginacion
{
    public const int TamanoPorDefecto = 50;
    public const int TamanoMaximo = 200;

    /// <summary>Página desde 1 y tamaño entre 1 y 200.</summary>
    public static (int Pagina, int Tamano) Normalizar(int? pagina, int? tamano) =>
        (Math.Max(pagina ?? 1, 1), Math.Clamp(tamano ?? TamanoPorDefecto, 1, TamanoMaximo));
}
