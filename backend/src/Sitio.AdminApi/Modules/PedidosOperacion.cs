using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Sitio.AdminApi.Security;
using Sitio.Application.Common;
using Sitio.Application.Configuracion;
using Sitio.Domain.Common;
using Sitio.Domain.Productos;
using Sitio.Domain.Seguridad;
using Sitio.Domain.Tienda;
using Sitio.Infrastructure.Persistence;

namespace Sitio.AdminApi.Modules;

public sealed record PedidoCliente(Guid? Id, string Nombre, string Telefono, string? Correo);

public sealed record PedidoZona(Guid Id, string Nombre);

/// <summary>Dato fiscal capturado en la web que no coincide con el del cliente del catálogo.</summary>
public sealed record DiferenciaFactura(string Campo, string? Pedido, string? Cliente);

public sealed record PedidoLinea(
    Guid Id, Guid ProductoId, string Nombre, string Sku, string Unidad, string? ClaveProdServ, decimal PrecioUnitario, decimal Cantidad, decimal Subtotal);

public sealed record PedidoReembolso(Guid Id, decimal Monto, string Motivo, string? Referencia, string Usuario, DateTime CreatedAt);

public sealed record PedidoPago(
    Guid Id, string Metodo, string Proveedor, string? ProveedorPagoId, string Estado, decimal Monto, string? Referencia, string Usuario,
    DateTime CreatedAt, IReadOnlyList<PedidoReembolso> Reembolsos);

public sealed record PedidoHistorial(long Id, string Campo, string? ValorAnterior, string ValorNuevo, string? Motivo, string Usuario, DateTime OcurridoAt);

/// <summary>
/// API-052: detalle del pedido. <c>Reserva</c>: reservada, convertida (venta), liberada, devuelta
/// (venta regresada al almacén al cancelar) o sin_reserva.
/// <c>ReembolsoPendiente</c>: cancelado con dinero cobrado (API-056 → API-058).
/// </summary>
public sealed record PedidoDetalle(
    Guid Id, string Folio, Guid SucursalId, string SucursalNombre, PedidoCliente Cliente, string TipoEntrega, PedidoZona? Zona,
    JsonElement? Direccion, string? Notas, string MetodoPago, string EstadoPago, string EstadoEntrega, string Reserva, bool ReembolsoPendiente,
    decimal Subtotal, decimal Envio, decimal Total, DateTime CreatedAt, DateTime UpdatedAt, DateTime? ExpiresAt, DateTime? PaidAt,
    bool RequiereFactura, JsonElement? DatosFactura, IReadOnlyList<DiferenciaFactura> DiferenciasFactura,
    IReadOnlyList<PedidoLinea> Lineas, IReadOnlyList<PedidoPago> Pagos, IReadOnlyList<PedidoHistorial> Historial);

/// <summary>API-051: pedidos nuevos o cambiados y la marca para la siguiente consulta.</summary>
public sealed record CambiosPedidos(IReadOnlyList<PedidoResumen> Items, DateTime Marca);

public sealed record ResumenMetodo(string Metodo, int Pedidos, decimal Total);

/// <summary>API-059: resumen de los pedidos creados en el día (hora del negocio). Los cancelados no suman.</summary>
public sealed record ResumenDia(
    string Fecha, int Pedidos, int Cancelados, decimal Total, decimal Cobrado, int PendientesPago, int PendientesEntrega,
    IReadOnlyList<ResumenMetodo> PorMetodo);

public sealed record RegistrarPagoManual(string? Metodo, DateTimeOffset? Fecha, string? Referencia);

public sealed record CambiarEntregaPedido(string? Estado, string? Motivo);

public sealed record CancelarPedido(string? Motivo);

public sealed record EntregarYCobrar(string? Referencia);

/// <summary>
/// API-051 a API-059: consulta y operación de pedidos. Cada acción corre en una transacción con el
/// pedido bloqueado (FOR UPDATE): dos usuarios a la vez se serializan y el segundo ve el estado
/// nuevo. El inventario lo mueve la BD (fn_convertir_reserva_venta / fn_liberar_reserva, DB-045), que
/// aplica cada conversión o liberación una sola vez. El historial lo escribe un trigger (DB-032) con
/// el usuario de la sesión y el motivo de <c>sitio.motivo</c>.
/// </summary>
public static partial class PedidosEndpoints
{
    /// <summary>Solape de la marca de API-051: cubre transacciones que confirman unos segundos tarde.</summary>
    private static readonly TimeSpan SolapeCambios = TimeSpan.FromSeconds(5);

    private const int MaxCambios = 200;

    private static readonly ClaveMetodoPago[] MetodosManuales =
        [ClaveMetodoPago.EfectivoMostrador, ClaveMetodoPago.EfectivoDomicilio, ClaveMetodoPago.Spei];

    private static void MapConsultas(RouteGroupBuilder pedidos)
    {
        // API-051: polling del admin cada 30 s (ADM-031).
        pedidos.MapGet("/changes", async Task<IResult> (string? since, SitioDbContext db, TimeProvider reloj, CancellationToken ct) =>
        {
            if (Normalizar.Texto(since) is not { } texto
                || !DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var desde))
            {
                return Invalido("since", "Usa una fecha y hora ISO 8601, p. ej. 2026-11-26T18:30:00Z.");
            }

            var ahora = reloj.GetUtcNow().UtcDateTime;
            var limite = desde.UtcDateTime;
            var items = await db.Pedidos.AsNoTracking()
                .Where(p => p.UpdatedAt > limite)
                .OrderBy(p => p.UpdatedAt).ThenBy(p => p.Folio)
                .Take(MaxCambios)
                .ToListAsync(ct);
            var marca = items.Count == MaxCambios ? items[^1].UpdatedAt : ahora - SolapeCambios;
            return TypedResults.Ok(new CambiosPedidos([.. items.Select(Resumen)], marca));
        });

        // API-059: resumen del día por la sucursal del usuario (el Administrador puede elegir una).
        pedidos.MapGet("/summary", async Task<IResult> (string? fecha, Guid? sucursal, IFiltroSucursal filtro, SitioDbContext db,
            TimeProvider reloj, CancellationToken ct) =>
        {
            if (filtro.SucursalId is { } propia && sucursal is { } otra && otra != propia)
            {
                return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Sin acceso a esa sucursal.");
            }

            DateOnly dia;
            if (Normalizar.Texto(fecha) is { } textoFecha)
            {
                if (!DateOnly.TryParseExact(textoFecha, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dia))
                {
                    return Invalido("fecha", "Usa una fecha AAAA-MM-DD.");
                }
            }
            else
            {
                dia = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), ZonaNegocio).DateTime);
            }

            var inicio = InicioDelDiaUtc(dia);
            var fin = InicioDelDiaUtc(dia.AddDays(1));
            var consulta = db.Pedidos.AsNoTracking().Where(p => p.CreatedAt >= inicio && p.CreatedAt < fin);
            if ((filtro.SucursalId ?? sucursal) is { } sucursalId)
            {
                consulta = consulta.Where(p => p.SucursalId == sucursalId);
            }

            var filas = await consulta
                .Select(p => new { p.MetodoPago, p.EstadoPago, p.EstadoEntrega, p.Total })
                .ToListAsync(ct);
            var vigentes = filas.Where(p => p.EstadoEntrega != EstadoEntrega.Cancelado).ToList();
            return TypedResults.Ok(new ResumenDia(
                dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                filas.Count,
                filas.Count - vigentes.Count,
                vigentes.Sum(p => p.Total),
                vigentes.Where(p => p.EstadoPago is EstadoPago.Pagado or EstadoPago.PagadoTrasVencimiento).Sum(p => p.Total),
                vigentes.Count(p => p.EstadoPago == EstadoPago.Pendiente),
                vigentes.Count(p => p.EstadoEntrega != EstadoEntrega.Entregado),
                [.. vigentes.GroupBy(p => p.MetodoPago).OrderBy(g => g.Key)
                    .Select(g => new ResumenMetodo(MetodosPago.Clave(g.Key), g.Count(), g.Sum(p => p.Total)))]));
        });

        // API-052: detalle. Un pedido de otra sucursal no existe para el usuario (filtro SEC-009) → 404.
        pedidos.MapGet("/{id:guid}", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
            await DetalleAsync(db, id, ct) is { } detalle ? TypedResults.Ok(detalle) : NoEncontrado());
    }

    private static void MapAcciones(RouteGroupBuilder pedidos)
    {
        // API-053: pago manual (efectivo o SPEI). Pide pedidos.marcar_pagado (regla de ruta propia).
        pedidos.MapPost("/{id:guid}/payments", async Task<IResult> (Guid id, RegistrarPagoManual cmd, SitioDbContext db, ICurrentUser usuario,
            TimeProvider reloj, CancellationToken ct) =>
        {
            ClaveMetodoPago? metodo = null;
            if (Normalizar.Texto(cmd.Metodo) is { } textoMetodo)
            {
                metodo = MetodosPago.Parse(textoMetodo.ToLowerInvariant());
                if (metodo is null)
                {
                    return Invalido("metodo", $"Usa {string.Join(", ", MetodosManuales.Select(MetodosPago.Clave))}.");
                }

                if (metodo == ClaveMetodoPago.Tarjeta)
                {
                    throw new BusinessRuleException("pago_tarjeta", "Los pagos con tarjeta los registra Mercado Pago; no se capturan a mano.");
                }
            }

            var ahora = reloj.GetUtcNow();
            if (cmd.Fecha is { } f && f > ahora.AddMinutes(5))
            {
                return Invalido("fecha", "La fecha del pago no puede ser futura.");
            }

            var referencia = Normalizar.Texto(cmd.Referencia);
            if (referencia?.Length > Pago.ReferenciaMaxLength)
            {
                return Invalido("referencia", $"Hasta {Pago.ReferenciaMaxLength} caracteres.");
            }

            var quien = usuario.UserName ?? AuditableEntity.SystemUser;
            return await EnTransaccionAsync(db, id, async pedido =>
            {
                var pagadoUtc = (cmd.Fecha ?? ahora).UtcDateTime;
                if (pagadoUtc < pedido.CreatedAt)
                {
                    throw new BusinessRuleException("fecha_invalida", "La fecha del pago no puede ser anterior al pedido.");
                }

                pedido.MarcarPagado(pagadoUtc);
                await ConvertirAsync(db, pedido.Id, quien, ct);
                db.Pagos.Add(Pago.Manual(pedido.Id, metodo ?? pedido.MetodoPago, pedido.Total, referencia, quien));
            }, ct);
        });

        // API-054: avanzar la entrega. Entregar sin pago es una excepción: motivo + pedidos.marcar_pagado.
        pedidos.MapPut("/{id:guid}/fulfillment", async Task<IResult> (Guid id, CambiarEntregaPedido cmd, SitioDbContext db, ICurrentUser usuario,
            ClaimsPrincipal principal, CancellationToken ct) =>
        {
            if (Normalizar.Texto(cmd.Estado) is not { } textoEstado || Parse<EstadoEntrega>(textoEstado) is not { } nuevo)
            {
                return Invalido("estado", $"Usa {Opciones<EstadoEntrega>()}.");
            }

            var motivo = Normalizar.Texto(cmd.Motivo);
            if (motivo?.Length > HistorialMotivoMaxLength)
            {
                return Invalido("motivo", $"Hasta {HistorialMotivoMaxLength} caracteres.");
            }

            if (motivo is not null && nuevo == EstadoEntrega.Entregado
                && !principal.HasClaim(ClaimsSitio.Permiso, Permisos.PedidosMarcarPagado))
            {
                return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Sin permiso para entregar sin pago.",
                    detail: "La entrega como excepción administrativa la autoriza quien puede registrar pagos.");
            }

            var quien = usuario.UserName ?? AuditableEntity.SystemUser;
            return await EnTransaccionAsync(db, id, async pedido =>
            {
                var convertida = pedido.EstadoPago == EstadoPago.Pagado
                    || (pedido.EstadoPago == EstadoPago.PagadoTrasVencimiento && await ReservaAsync(db, pedido.Id, ct) == "convertida");
                pedido.CambiarEntrega(nuevo, convertida, motivo);
                if (motivo is not null)
                {
                    await MotivoAsync(db, motivo, ct);
                }

                // Excepción: la mercancía sale aunque se deba el pago, así que la reserva pasa a venta.
                if (nuevo == EstadoEntrega.Entregado && !convertida)
                {
                    await ConvertirAsync(db, pedido.Id, quien, ct);
                }
            }, ct);
        });

        // API-055: efectivo a domicilio. Entregar y cobrar en una sola transacción: o todo o nada.
        pedidos.MapPost("/{id:guid}/deliver-and-pay", async Task<IResult> (Guid id, EntregarYCobrar? cmd, SitioDbContext db, ICurrentUser usuario,
            TimeProvider reloj, CancellationToken ct) =>
        {
            var referencia = Normalizar.Texto(cmd?.Referencia);
            if (referencia?.Length > Pago.ReferenciaMaxLength)
            {
                return Invalido("referencia", $"Hasta {Pago.ReferenciaMaxLength} caracteres.");
            }

            var quien = usuario.UserName ?? AuditableEntity.SystemUser;
            return await EnTransaccionAsync(db, id, async pedido =>
            {
                if (pedido.MetodoPago != ClaveMetodoPago.EfectivoDomicilio)
                {
                    throw new BusinessRuleException("metodo_no_aplica", "Entregar y cobrar es solo para pedidos de efectivo a domicilio.");
                }

                pedido.MarcarPagado(reloj.GetUtcNow().UtcDateTime);
                pedido.CambiarEntrega(EstadoEntrega.Entregado, ventaConvertida: true, motivoExcepcion: null);
                await ConvertirAsync(db, pedido.Id, quien, ct);
                db.Pagos.Add(Pago.Manual(pedido.Id, ClaveMetodoPago.EfectivoDomicilio, pedido.Total, referencia, quien));
            }, ct);
        });

        // API-056: cancelar con motivo. Libera la reserva; si ya era venta (pagado sin entregar), la
        // mercancía regresa al almacén (fn_devolver_venta_pedido). El dinero queda pendiente de reembolso.
        pedidos.MapPost("/{id:guid}/cancel", async Task<IResult> (Guid id, CancelarPedido cmd, SitioDbContext db, ICurrentUser usuario,
            CancellationToken ct) =>
        {
            var motivo = Normalizar.Texto(cmd.Motivo);
            if (motivo is null || motivo.Length > HistorialMotivoMaxLength)
            {
                return Invalido("motivo", $"Escribe el motivo de la cancelación (hasta {HistorialMotivoMaxLength} caracteres).");
            }

            var quien = usuario.UserName ?? AuditableEntity.SystemUser;
            return await EnTransaccionAsync(db, id, async pedido =>
            {
                pedido.Cancelar();
                await MotivoAsync(db, motivo, ct);
                await LiberarODevolverAsync(db, pedido.Id, quien, ct);
            }, ct);
        });
    }

    /// <summary>Un pedido cancelado no aparta ni vende: libera la reserva o devuelve la venta (DB-045).</summary>
    private static async Task LiberarODevolverAsync(SitioDbContext db, Guid pedido, string usuario, CancellationToken ct)
    {
        if (await FuncionReservaAsync(db, "SELECT fn_liberar_reserva(@pedido, @usuario)", pedido, usuario, ct) == "ya_convertido")
        {
            await FuncionReservaAsync(db, "SELECT fn_devolver_venta_pedido(@pedido, @usuario)", pedido, usuario, ct);
        }
    }

    /// <summary>Largo máximo del motivo en el historial (mismo que el de los reembolsos).</summary>
    private const int HistorialMotivoMaxLength = Reembolso.MotivoMaxLength;

    /// <summary>
    /// Bloquea el pedido, aplica <paramref name="accion"/>, guarda y confirma. Cualquier excepción
    /// (regla de negocio, inventario) revierte todo. Responde el detalle actualizado.
    /// </summary>
    private static async Task<IResult> EnTransaccionAsync(SitioDbContext db, Guid id, Func<Pedido, Task> accion, CancellationToken ct)
    {
        if (!await db.Pedidos.AnyAsync(p => p.Id == id, ct))
        {
            return NoEncontrado();
        }

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await db.Database.ExecuteSqlAsync($"SELECT 1 FROM pedido WHERE id = {id} FOR UPDATE", ct);
            var pedido = await db.Pedidos.SingleAsync(p => p.Id == id, ct);
            await accion(pedido);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        return TypedResults.Ok(await DetalleAsync(db, id, ct));
    }

    /// <summary>Motivo del cambio para el historial (DB-032); vive solo en esta transacción.</summary>
    private static Task<int> MotivoAsync(SitioDbContext db, string motivo, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT set_config('sitio.motivo', {motivo}, true)", ct);

    /// <summary>Convierte la reserva en venta. Si ya se había liberado (pedido vencido), no hay qué vender → 409.</summary>
    private static async Task ConvertirAsync(SitioDbContext db, Guid pedido, string usuario, CancellationToken ct)
    {
        var resultado = await FuncionReservaAsync(db, "SELECT fn_convertir_reserva_venta(@pedido, @usuario)", pedido, usuario, ct);
        if (resultado == "ya_liberado")
        {
            throw new BusinessRuleException("reserva_liberada",
                "La reserva de este pedido ya se liberó; primero vuelve a apartar la mercancía (pago tras vencimiento).");
        }
    }

    private static async Task<string?> FuncionReservaAsync(SitioDbContext db, string sql, Guid pedido, string usuario, CancellationToken ct)
    {
        var conexion = db.Database.GetDbConnection();
        await using var comando = conexion.CreateCommand();
        comando.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        comando.CommandText = sql;
        comando.Parameters.Add(new NpgsqlParameter("pedido", pedido));
        comando.Parameters.Add(new NpgsqlParameter("usuario", usuario));
        try
        {
            return await comando.ExecuteScalarAsync(ct) as string;
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.CheckViolation && e.ConstraintName == "STOCK_INSUFICIENTE")
        {
            throw new BusinessRuleException("STOCK_INSUFICIENTE",
                $"{e.MessageText} No hay existencias para surtirlo: reembolsa el pago o registra una entrada de inventario.");
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.CheckViolation)
        {
            throw new BusinessRuleException("inventario_inconsistente",
                "El inventario del pedido no cuadra (almacén inactivo o existencias movidas). Revisa las existencias.");
        }
    }

    /// <summary>Estado de la reserva según los movimientos del pedido (DB-045).</summary>
    private static async Task<string> ReservaAsync(SitioDbContext db, Guid pedido, CancellationToken ct)
    {
        var tipos = await db.MovimientosInventario.AsNoTracking()
            .Where(m => m.PedidoId == pedido && (m.Tipo == TipoMovimiento.Reserva || m.Tipo == TipoMovimiento.Entrega
                || m.Tipo == TipoMovimiento.Liberacion || m.Tipo == TipoMovimiento.Entrada))
            .Select(m => m.Tipo).Distinct().ToListAsync(ct);
        return tipos.Contains(TipoMovimiento.Entrada) ? "devuelta"
            : tipos.Contains(TipoMovimiento.Entrega) ? "convertida"
            : tipos.Contains(TipoMovimiento.Liberacion) ? "liberada"
            : tipos.Contains(TipoMovimiento.Reserva) ? "reservada"
            : "sin_reserva";
    }

    private static async Task<PedidoDetalle?> DetalleAsync(SitioDbContext db, Guid id, CancellationToken ct)
    {
        var p = await db.Pedidos.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (p is null)
        {
            return null;
        }

        var sucursal = await db.Sucursales.AsNoTracking().Where(s => s.Id == p.SucursalId).Select(s => s.Nombre).SingleOrDefaultAsync(ct) ?? "";
        var zona = p.ZonaEntregaId is { } zonaId
            ? await db.ZonasEntrega.AsNoTracking().Where(z => z.Id == zonaId).Select(z => new PedidoZona(z.Id, z.Nombre)).SingleOrDefaultAsync(ct)
            : null;
        var lineas = await db.LineasPedido.AsNoTracking().Where(l => l.PedidoId == id).OrderBy(l => l.Nombre)
            .Select(l => new PedidoLinea(l.Id, l.ProductoId, l.Nombre, l.Sku, l.Unidad, l.ClaveProdServ, l.PrecioUnitario, l.Cantidad, l.Subtotal))
            .ToListAsync(ct);
        var pagos = await db.Pagos.AsNoTracking().Where(x => x.PedidoId == id).OrderBy(x => x.CreatedAt).ToListAsync(ct);
        var pagoIds = pagos.Select(x => x.Id).ToList();
        var reembolsos = await db.Reembolsos.AsNoTracking().Where(r => pagoIds.Contains(r.PagoId)).OrderBy(r => r.CreatedAt).ToListAsync(ct);
        var historial = await db.HistorialPedidos.AsNoTracking().Where(h => h.PedidoId == id).OrderBy(h => h.OcurridoAt).ThenBy(h => h.Id)
            .Select(h => new PedidoHistorial(h.Id, h.Campo, h.ValorAnterior, h.ValorNuevo, h.Motivo, h.Usuario, h.OcurridoAt))
            .ToListAsync(ct);

        var datosFactura = Json(p.DatosFactura);
        var diferencias = new List<DiferenciaFactura>();
        if (p.RequiereFactura && p.ClienteId is { } clienteId && datosFactura is { ValueKind: JsonValueKind.Object } capturados
            && await db.Clientes.AsNoTracking().SingleOrDefaultAsync(c => c.Id == clienteId, ct) is { } cliente)
        {
            void Comparar(string campo, string? delCliente)
            {
                var delPedido = capturados.TryGetProperty(campo, out var v) && v.ValueKind == JsonValueKind.String ? Normalizar.Texto(v.GetString()) : null;
                if (delPedido is not null && !string.Equals(delPedido, Normalizar.Texto(delCliente), StringComparison.OrdinalIgnoreCase))
                {
                    diferencias.Add(new DiferenciaFactura(campo, delPedido, delCliente));
                }
            }

            Comparar("rfc", cliente.Rfc);
            Comparar("razonSocial", cliente.RazonSocial);
            Comparar("regimenFiscal", cliente.RegimenFiscal);
            Comparar("usoCfdi", cliente.UsoCfdi);
            Comparar("codigoPostal", cliente.CodigoPostal);
        }

        return new PedidoDetalle(
            p.Id, p.FolioTexto, p.SucursalId, sucursal, new PedidoCliente(p.ClienteId, p.ClienteNombre, p.ClienteTelefono, p.ClienteCorreo),
            Clave(p.TipoEntrega), zona, Json(p.DireccionEntrega), p.Notas, MetodosPago.Clave(p.MetodoPago), Clave(p.EstadoPago),
            Clave(p.EstadoEntrega), await ReservaAsync(db, id, ct), p.ReembolsoPendiente, p.Subtotal, p.Envio, p.Total, p.CreatedAt, p.UpdatedAt,
            p.ExpiresAt, p.PaidAt, p.RequiereFactura, datosFactura, diferencias, lineas,
            [.. pagos.Select(x => new PedidoPago(x.Id, MetodosPago.Clave(x.Metodo), Clave(x.Proveedor), x.ProveedorPagoId, Clave(x.Estado), x.Monto,
                x.Referencia, x.Usuario, x.CreatedAt,
                [.. reembolsos.Where(r => r.PagoId == x.Id).Select(r => new PedidoReembolso(r.Id, r.Monto, r.Motivo, r.ProveedorReembolsoId, r.Usuario, r.CreatedAt))]))],
            historial);
    }

    private static JsonElement? Json(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        using var documento = JsonDocument.Parse(texto);
        return documento.RootElement.Clone();
    }

    private static ProblemHttpResult NoEncontrado() =>
        TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Pedido no encontrado.");
}
