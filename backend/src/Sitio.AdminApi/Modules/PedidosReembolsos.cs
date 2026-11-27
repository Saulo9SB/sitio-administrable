using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Security;
using Sitio.Application.Common;
using Sitio.Application.Configuracion;
using Sitio.Domain.Common;
using Sitio.Domain.Seguridad;
using Sitio.Domain.Tienda;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

/// <summary>API-058: reembolso hecho fuera del sistema. Sin monto se reembolsa todo lo que queda.</summary>
public sealed record RegistrarReembolso(decimal? Monto, string? Referencia, string? Motivo);

/// <summary>API-057: decisión sobre un pago que llegó después del vencimiento (<c>surtir</c> o <c>reembolsar</c>).</summary>
public sealed record AtenderPagoTardio(string? Decision, string? Motivo, string? Referencia);

/// <summary>API-065: cliente del catálogo al que se liga el pedido.</summary>
public sealed record AsignarClientePedido(Guid? ClienteId, string? Motivo);

/// <summary>
/// API-057, API-058 y API-065: reembolsos, pago tardío y cliente del pedido. Mismo esquema que
/// <see cref="MapAcciones"/>: transacción con el pedido bloqueado y el detalle como respuesta.
/// Reembolsar y atender el pago tardío piden pedidos.marcar_pagado (regla de ruta propia).
/// </summary>
public static partial class PedidosEndpoints
{
    private const string MotivoSurtirPorOmision = "Pago tras vencimiento: se surte el pedido.";

    private static void MapReembolsos(RouteGroupBuilder pedidos)
    {
        // API-058: registra un reembolso (total o parcial) ya hecho en Mercado Pago, efectivo o SPEI.
        pedidos.MapPost("/{id:guid}/refund", async Task<IResult> (Guid id, RegistrarReembolso cmd, SitioDbContext db, ICurrentUser usuario,
            CancellationToken ct) =>
        {
            if (ValidarDatosReembolso(cmd.Monto, cmd.Referencia, cmd.Motivo, motivoObligatorio: true) is { } error)
            {
                return error;
            }

            var quien = usuario.UserName ?? AuditableEntity.SystemUser;
            return await EnTransaccionAsync(db, id, pedido =>
                ReembolsarAsync(db, pedido, cmd.Monto, Normalizar.Texto(cmd.Referencia), Normalizar.Texto(cmd.Motivo)!, quien, ct), ct);
        });

        // API-057: pago tras vencimiento. Surtir vuelve a apartar (si hay) y vende; reembolsar cancela,
        // regresa la mercancía si ya era venta y registra el reembolso total.
        pedidos.MapPost("/{id:guid}/late-payment", async Task<IResult> (Guid id, AtenderPagoTardio cmd, SitioDbContext db, ICurrentUser usuario,
            CancellationToken ct) =>
        {
            var decision = Normalizar.Texto(cmd.Decision)?.ToLowerInvariant();
            if (decision is not ("surtir" or "reembolsar"))
            {
                return Invalido("decision", "Usa surtir o reembolsar.");
            }

            var reembolsar = decision == "reembolsar";
            if (ValidarDatosReembolso(null, cmd.Referencia, cmd.Motivo, motivoObligatorio: reembolsar) is { } error)
            {
                return error;
            }

            var motivo = Normalizar.Texto(cmd.Motivo);
            var quien = usuario.UserName ?? AuditableEntity.SystemUser;
            return await EnTransaccionAsync(db, id, async pedido =>
            {
                pedido.ValidarPagoTardio();
                if (reembolsar)
                {
                    if (pedido.EstadoEntrega != EstadoEntrega.Cancelado)
                    {
                        pedido.Cancelar();
                    }

                    await LiberarODevolverAsync(db, pedido.Id, quien, ct);
                    await ReembolsarAsync(db, pedido, null, Normalizar.Texto(cmd.Referencia), motivo!, quien, ct);
                    return;
                }

                pedido.SurtirPagoTardio();
                await MotivoAsync(db, motivo ?? MotivoSurtirPorOmision, ct);
                await FuncionReservaAsync(db, "SELECT fn_surtir_pago_tardio(@pedido, @usuario)", pedido.Id, quien, ct);
            }, ct);
        });
    }

    private static void MapClientePedido(RouteGroupBuilder admin, RouteGroupBuilder pedidos)
    {
        // API-065: liga el pedido a un cliente del catálogo; el historial guarda el nombre anterior y el nuevo.
        pedidos.MapPut("/{id:guid}/customer", async Task<IResult> (Guid id, AsignarClientePedido cmd, SitioDbContext db, ICurrentUser usuario,
            CancellationToken ct) =>
        {
            if (cmd.ClienteId is not { } clienteId)
            {
                return Invalido("clienteId", "Elige el cliente.");
            }

            var motivo = Normalizar.Texto(cmd.Motivo);
            if (motivo?.Length > HistorialMotivoMaxLength)
            {
                return Invalido("motivo", $"Hasta {HistorialMotivoMaxLength} caracteres.");
            }

            var cliente = await db.Clientes.AsNoTracking().Where(c => c.Id == clienteId)
                .Select(c => new { c.Nombre, c.Activo }).SingleOrDefaultAsync(ct);
            if (cliente is null)
            {
                return Invalido("clienteId", "El cliente no existe.");
            }

            var quien = usuario.UserName ?? AuditableEntity.SystemUser;
            return await EnTransaccionAsync(db, id, async pedido =>
            {
                if (pedido.ClienteId == clienteId)
                {
                    return;
                }

                var anterior = pedido.ClienteId is { } previo
                    ? await db.Clientes.AsNoTracking().Where(c => c.Id == previo).Select(c => c.Nombre).SingleOrDefaultAsync(ct)
                    : null;
                pedido.AsignarCliente(clienteId, cliente.Activo);
                db.HistorialPedidos.Add(HistorialPedido.CambioCliente(
                    pedido.Id, Recortar(anterior), Recortar(cliente.Nombre)!, motivo, quien));
            }, ct);
        });

        // API-065: pedidos de un cliente (más reciente primero), solo de la sucursal del usuario (filtro SEC-009).
        admin.MapGet("/customers/{id:guid}/orders", async Task<IResult> (Guid id, int? pagina, int? tamano, ClaimsPrincipal principal,
            SitioDbContext db, CancellationToken ct) =>
        {
            if (!principal.HasClaim(ClaimsSitio.Permiso, Permisos.PedidosVer))
            {
                return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Sin permiso para ver pedidos.");
            }

            if (!await db.Clientes.AnyAsync(c => c.Id == id, ct))
            {
                return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "El cliente no existe.");
            }

            var consulta = db.Pedidos.AsNoTracking().Where(p => p.ClienteId == id);
            var (numero, size) = Paginacion.Normalizar(pagina, tamano);
            var total = await consulta.CountAsync(ct);
            var items = await consulta.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Folio)
                .Skip((numero - 1) * size).Take(size)
                .ToListAsync(ct);
            return TypedResults.Ok(new Pagina<PedidoResumen>([.. items.Select(Resumen)], total, numero, size));
        }).WithTags("pedidos");
    }

    private static string? Recortar(string? texto) =>
        texto is { Length: > HistorialPedido.ValorMaxLength } ? texto[..HistorialPedido.ValorMaxLength] : texto;

    private static ValidationProblem? ValidarDatosReembolso(decimal? monto, string? referencia, string? motivo, bool motivoObligatorio)
    {
        if (monto is { } m && (m <= 0 || decimal.Round(m, 2) != m))
        {
            return Invalido("monto", "Escribe un monto mayor a cero, con hasta dos decimales.");
        }

        if (Normalizar.Texto(referencia)?.Length > Reembolso.ProveedorIdMaxLength)
        {
            return Invalido("referencia", $"Hasta {Reembolso.ProveedorIdMaxLength} caracteres.");
        }

        var texto = Normalizar.Texto(motivo);
        if ((motivoObligatorio && texto is null) || texto?.Length > Reembolso.MotivoMaxLength)
        {
            return Invalido("motivo", $"Escribe el motivo del reembolso (hasta {Reembolso.MotivoMaxLength} caracteres).");
        }

        return null;
    }

    /// <summary>
    /// Reparte el reembolso entre los pagos aprobados (el más reciente primero) sin pasar de lo cobrado
    /// menos lo ya reembolsado. Si cubre todo, el pago queda reembolsado (con motivo en el historial).
    /// </summary>
    private static async Task ReembolsarAsync(SitioDbContext db, Pedido pedido, decimal? monto, string? referencia, string motivo, string quien,
        CancellationToken ct)
    {
        pedido.ValidarReembolso(total: false);
        var pagos = await db.Pagos.AsNoTracking()
            .Where(p => p.PedidoId == pedido.Id && p.Estado == EstadoMovimientoPago.Aprobado)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new { p.Id, p.Monto })
            .ToListAsync(ct);
        var ids = pagos.Select(p => p.Id).ToList();
        var previos = await db.Reembolsos.AsNoTracking().Where(r => ids.Contains(r.PagoId))
            .GroupBy(r => r.PagoId).Select(g => new { PagoId = g.Key, Monto = g.Sum(r => r.Monto) })
            .ToDictionaryAsync(x => x.PagoId, x => x.Monto, ct);
        var saldo = pagos.Sum(p => p.Monto) - previos.Values.Sum();
        if (saldo <= 0)
        {
            throw new BusinessRuleException("sin_pagos", "El pedido no tiene pagos registrados que reembolsar.");
        }

        var importe = monto ?? saldo;
        if (importe > saldo)
        {
            throw new BusinessRuleException("monto_excede",
                $"Solo quedan ${saldo.ToString("N2", CultureInfo.GetCultureInfo("es-MX"))} por reembolsar.");
        }

        var total = importe == saldo;
        pedido.ValidarReembolso(total);
        if (referencia is not null && await db.Reembolsos.AnyAsync(r => r.ProveedorReembolsoId == referencia, ct))
        {
            throw new BusinessRuleException("reembolso_duplicado", "Esa referencia de reembolso ya está registrada.");
        }

        var pendiente = importe;
        foreach (var pago in pagos)
        {
            var libre = pago.Monto - previos.GetValueOrDefault(pago.Id);
            if (libre <= 0)
            {
                continue;
            }

            var parte = Math.Min(libre, pendiente);
            db.Reembolsos.Add(Reembolso.Registrar(pago.Id, parte, motivo, referencia, quien));
            referencia = null; // La referencia es única: va en la primera parte.
            pendiente -= parte;
            if (pendiente == 0)
            {
                break;
            }
        }

        if (total)
        {
            pedido.MarcarReembolsado();
            await MotivoAsync(db, motivo, ct);
        }
    }
}
