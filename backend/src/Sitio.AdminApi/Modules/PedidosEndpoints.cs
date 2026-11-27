using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Sitio.Application.Common;
using Sitio.Application.Configuracion;
using Sitio.Domain.Tienda;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

/// <summary>API-050: renglón de la lista de pedidos del admin. Estados y claves en snake_case, como en la BD.</summary>
public sealed record PedidoResumen(
    Guid Id, string Folio, Guid SucursalId, string ClienteNombre, string ClienteTelefono, string TipoEntrega, string MetodoPago,
    string EstadoPago, string EstadoEntrega, bool RequiereFactura, decimal Total, DateTime CreatedAt, DateTime? ExpiresAt, DateTime? PaidAt);

/// <summary>
/// API-050: pedidos del admin (<c>/api/admin/orders</c>). La lista es paginada, del más reciente al más
/// viejo, y siempre filtrada por la sucursal del usuario (SEC-009): además del filtro global de
/// <see cref="Pedido"/>, la consulta compara la sucursal explícitamente para usar los índices de DB-046.
/// </summary>
public static partial class PedidosEndpoints
{
    /// <summary>
    /// Zona horaria del negocio para interpretar <c>desde</c>/<c>hasta</c> (días completos e inclusivos).
    /// Centro de México: UTC−6 todo el año desde 2022.
    /// </summary>
    private static readonly TimeZoneInfo ZonaNegocio =
        TimeZoneInfo.TryFindSystemTimeZoneById("America/Mexico_City", out var zona)
            ? zona
            : TimeZoneInfo.CreateCustomTimeZone("Centro de México", TimeSpan.FromHours(-6), "Centro de México", "Centro de México");

    public static RouteGroupBuilder MapPedidos(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        var pedidos = admin.MapGroup("/orders").WithTags("pedidos");
        MapLista(pedidos);
        MapConsultas(pedidos);
        MapAcciones(pedidos);
        MapReembolsos(pedidos);
        MapClientePedido(admin, pedidos);
        return admin;
    }

    private static void MapLista(RouteGroupBuilder pedidos)
    {
        pedidos.MapGet("/", async Task<IResult> (
            string? estadoPago, string? estadoEntrega, string? tipoEntrega, string? metodo, string? desde, string? hasta, string? q,
            Guid? sucursal, int? pagina, int? tamano, IFiltroSucursal filtro, SitioDbContext db, CancellationToken ct) =>
        {
            // Un usuario de sucursal solo ve la suya; pedir otra es un 403 (como en zonas de entrega).
            if (filtro.SucursalId is { } propia && sucursal is { } otra && otra != propia)
            {
                return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Sin acceso a esa sucursal.");
            }

            var consulta = db.Pedidos.AsNoTracking();
            if ((filtro.SucursalId ?? sucursal) is { } sucursalId)
            {
                consulta = consulta.Where(p => p.SucursalId == sucursalId);
            }

            if (Normalizar.Texto(estadoPago) is { } textoPago)
            {
                if (Parse<EstadoPago>(textoPago) is not { } valor)
                {
                    return Invalido("estadoPago", $"Usa {Opciones<EstadoPago>()}.");
                }

                consulta = consulta.Where(p => p.EstadoPago == valor);
            }

            if (Normalizar.Texto(estadoEntrega) is { } textoEntrega)
            {
                if (Parse<EstadoEntrega>(textoEntrega) is not { } valor)
                {
                    return Invalido("estadoEntrega", $"Usa {Opciones<EstadoEntrega>()}.");
                }

                consulta = consulta.Where(p => p.EstadoEntrega == valor);
            }

            if (Normalizar.Texto(tipoEntrega) is { } textoTipo)
            {
                if (Parse<TipoEntrega>(textoTipo) is not { } valor)
                {
                    return Invalido("tipoEntrega", $"Usa {Opciones<TipoEntrega>()}.");
                }

                consulta = consulta.Where(p => p.TipoEntrega == valor);
            }

            if (Normalizar.Texto(metodo) is { } textoMetodo)
            {
                if (MetodosPago.Parse(textoMetodo.ToLowerInvariant()) is not { } valor)
                {
                    return Invalido("metodo", $"Usa {Opciones<ClaveMetodoPago>()}.");
                }

                consulta = consulta.Where(p => p.MetodoPago == valor);
            }

            DateOnly? fechaDesde = null, fechaHasta = null;
            if (Normalizar.Texto(desde) is { } textoDesde)
            {
                if (!DateOnly.TryParseExact(textoDesde, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                {
                    return Invalido("desde", "Usa una fecha AAAA-MM-DD.");
                }

                fechaDesde = d;
                var inicio = InicioDelDiaUtc(d);
                consulta = consulta.Where(p => p.CreatedAt >= inicio);
            }

            if (Normalizar.Texto(hasta) is { } textoHasta)
            {
                if (!DateOnly.TryParseExact(textoHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var h))
                {
                    return Invalido("hasta", "Usa una fecha AAAA-MM-DD.");
                }

                fechaHasta = h;
                var fin = InicioDelDiaUtc(h.AddDays(1));
                consulta = consulta.Where(p => p.CreatedAt < fin);
            }

            if (fechaDesde > fechaHasta)
            {
                return Invalido("hasta", "La fecha final no puede ser anterior a la inicial.");
            }

            if (Normalizar.Texto(q) is { } termino)
            {
                // Folio ("F-000123", "f000123" o "123"), teléfono por dígitos (desde 3) y nombre sin acentos.
                // Con prefijo "F" es solo folio: sus dígitos no se buscan en el teléfono.
                var folioMatch = FolioRegex().Match(termino);
                long? folio = folioMatch.Success
                    && long.TryParse(folioMatch.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
                var digitos = termino.StartsWith('F') || termino.StartsWith('f') ? "" : Normalizar.Digitos(termino) ?? "";
                consulta = consulta.Where(p =>
                    (folio != null && p.Folio == folio)
                    || (digitos.Length >= 3 && p.ClienteTelefono.Contains(digitos))
                    || SitioDbContext.NormalizarNombre(p.ClienteNombre).Contains(SitioDbContext.NormalizarNombre(termino)));
            }

            var (numero, size) = Paginacion.Normalizar(pagina, tamano);
            var total = await consulta.CountAsync(ct);
            var items = await consulta.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Folio)
                .Skip((numero - 1) * size).Take(size)
                .ToListAsync(ct);
            return TypedResults.Ok(new Pagina<PedidoResumen>([.. items.Select(Resumen)], total, numero, size));
        });
    }

    private static PedidoResumen Resumen(Pedido p) => new(
        p.Id, p.FolioTexto, p.SucursalId, p.ClienteNombre, p.ClienteTelefono, Clave(p.TipoEntrega), MetodosPago.Clave(p.MetodoPago),
        Clave(p.EstadoPago), Clave(p.EstadoEntrega), p.RequiereFactura, p.Total, p.CreatedAt, p.ExpiresAt, p.PaidAt);

    private static DateTime InicioDelDiaUtc(DateOnly dia) =>
        TimeZoneInfo.ConvertTimeToUtc(dia.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), ZonaNegocio);

    /// <summary>Nombre del enum en snake_case (<c>PagadoTrasVencimiento</c> → <c>pagado_tras_vencimiento</c>), como en la BD.</summary>
    internal static string Clave<T>(T valor) where T : struct, Enum
    {
        var nombre = valor.ToString();
        var texto = new StringBuilder(nombre.Length + 4);
        for (var i = 0; i < nombre.Length; i++)
        {
            if (i > 0 && char.IsUpper(nombre[i]))
            {
                texto.Append('_');
            }

            texto.Append(char.ToLowerInvariant(nombre[i]));
        }

        return texto.ToString();
    }

    private static T? Parse<T>(string texto) where T : struct, Enum =>
        Enum.GetValues<T>().Cast<T?>().FirstOrDefault(v => string.Equals(Clave(v!.Value), texto, StringComparison.OrdinalIgnoreCase));

    private static string Opciones<T>() where T : struct, Enum => string.Join(", ", Enum.GetValues<T>().Select(v => Clave(v)));

    private static ValidationProblem Invalido(string campo, string mensaje) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensaje] }, title: "Hay datos por corregir.");

    [GeneratedRegex("^(?:F-?)?0*([0-9]{1,18})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FolioRegex();
}
