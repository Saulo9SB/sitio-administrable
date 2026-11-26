using Microsoft.EntityFrameworkCore;
using Sitio.AdminApi.Errors;
using Sitio.Application.Catalogos;
using Sitio.Application.Common;
using Sitio.Application.Configuracion;
using Sitio.Domain.Common;
using Sitio.Domain.Productos;
using Sitio.Domain.Tienda;
using Sitio.Infrastructure.Persistence;
using static Sitio.AdminApi.Modules.ContenidoEndpoints;

namespace Sitio.AdminApi.Modules;

/// <summary>API-030 (categorías), API-031 (aplicar datos SAT a sus productos), API-048 (métodos de pago) y API-067 (consulta de auditoría).</summary>
public static class CategoriasMetodosAuditoriaEndpoints
{
    public static RouteGroupBuilder MapCategoriasMetodosAuditoria(this RouteGroupBuilder admin)
    {
        ArgumentNullException.ThrowIfNull(admin);
        MapCategorias(admin.MapGroup("/categories").WithTags("categorias"));
        MapMetodos(admin.MapGroup("/payment-methods").WithTags("tienda"));
        MapAuditoria(admin.MapGroup("/audit").WithTags("auditoria"));
        return admin;
    }

    // ---------------- Categorías ----------------

    private static void MapCategorias(RouteGroupBuilder categorias)
    {
        categorias.MapGet("/", async (bool? activa, SitioDbContext db, CancellationToken ct) =>
            TypedResults.Ok((await db.Categorias.AsNoTracking()
                .Where(c => activa == null || c.Activa == activa)
                .OrderBy(c => c.Orden).ThenBy(c => c.Nombre)
                .ToListAsync(ct)).Select(Respuesta)));

        categorias.MapGet("/{id:guid}", async Task<IResult> (Guid id, SitioDbContext db, CancellationToken ct) =>
            await db.Categorias.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct) is { } categoria
                ? TypedResults.Ok(Respuesta(categoria))
                : ApiResults.NoEncontrado("La categoría no existe."));

        categorias.MapPost("/", async (GuardarCategoria cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var nombre = Normalizar.Texto(cmd.Nombre)!;
            var orden = (await db.Categorias.Select(c => (int?)c.Orden).MaxAsync(ct) ?? 0) + 1;
            var categoria = new Categoria(nombre, Normalizar.Texto(cmd.Slug) ?? Texto.Slug(nombre), orden);
            Editar(categoria, cmd);
            db.Categorias.Add(categoria);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"{AdminEndpoints.Prefix}/categories/{categoria.Id}", Respuesta(categoria));
        }).WithValidation<GuardarCategoria>();

        categorias.MapPut("/{id:guid}", async Task<IResult> (Guid id, GuardarCategoria cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Categorias.SingleOrDefaultAsync(c => c.Id == id, ct) is not { } categoria)
            {
                return ApiResults.NoEncontrado("La categoría no existe.");
            }

            if (cmd.MostrarEnMenu && !categoria.Activa)
            {
                throw new BusinessRuleException("categoria_inactiva_en_menu", "Una categoría inactiva no puede mostrarse en el menú.");
            }

            Editar(categoria, cmd);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(categoria));
        }).WithValidation<GuardarCategoria>();

        // RN-PR10: no se desactiva una categoría que tienen productos publicados (en cualquier posición).
        categorias.MapPatch("/{id:guid}/estado", async Task<IResult> (Guid id, CambiarEstado cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (await db.Categorias.SingleOrDefaultAsync(c => c.Id == id, ct) is not { } categoria)
            {
                return ApiResults.NoEncontrado("La categoría no existe.");
            }

            if (!cmd.Activo && await db.ProductoCategorias.AnyAsync(
                    pc => pc.CategoriaId == id && db.Productos.Any(p => p.Id == pc.ProductoId && p.Estado == EstadoProducto.Publicado), ct))
            {
                throw new BusinessRuleException("categoria_con_productos", "La categoría tiene productos publicados; muévelos o desactívalos primero.");
            }

            categoria.CambiarEstado(cmd.Activo);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(Respuesta(categoria));
        });

        categorias.MapPut("/orden", async (Reordenar cmd, SitioDbContext db, CancellationToken ct) =>
        {
            var todas = await db.Categorias.ToListAsync(ct);
            if (!todas.Select(c => c.Id).ToHashSet().SetEquals(cmd.Ids!))
            {
                throw new BusinessRuleException("orden_incompleto", "Envía todas las categorías, cada una una vez.");
            }

            for (var i = 0; i < cmd.Ids!.Count; i++)
            {
                todas.Single(c => c.Id == cmd.Ids[i]).CambiarOrden(i + 1);
            }

            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(todas.OrderBy(c => c.Orden).Select(Respuesta));
        }).WithValidation<Reordenar>();

        categorias.MapPost("/{id:guid}/apply-sat", AplicarSatAsync).WithValidation<AplicarSatCategoria>();
    }

    /// <summary>
    /// API-031: aplica los datos SAT actuales de la categoría a los productos que la tienen como
    /// principal, solo en los campos pedidos y solo si el valor del producto es el anterior de la
    /// categoría (null = vacío; en la tasa, null = exento). Sin <c>confirmar</c> devuelve la vista
    /// previa sin cambiar nada (mitigación del cambio masivo). Al confirmar, todo va en una
    /// transacción; si un producto publicado quedara incompleto, la BD lo impide (409).
    /// </summary>
    private static async Task<IResult> AplicarSatAsync(Guid id, AplicarSatCategoria cmd, SitioDbContext db, CancellationToken ct)
    {
        if (await db.Categorias.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct) is not { } categoria)
        {
            return ApiResults.NoEncontrado("La categoría no existe.");
        }

        var anterior = cmd.Anterior!;
        var claveAnterior = Normalizar.Digitos(anterior.ClaveProdServ);
        var objetoAnterior = Normalizar.Texto(anterior.ObjetoImpuesto);
        var tasaAnterior = anterior.TasaIva;

        // Un campo cuyo valor no cambió en la categoría no tiene nada que aplicar.
        var aplicaClave = cmd.Campos!.Contains(CamposSat.ClaveProdServ) && claveAnterior != categoria.ClaveProdServSugerida;
        var aplicaObjeto = cmd.Campos!.Contains(CamposSat.ObjetoImpuesto) && objetoAnterior != categoria.ObjetoImpuestoSugerido;
        var aplicaTasa = cmd.Campos!.Contains(CamposSat.TasaIva) && tasaAnterior != categoria.TasaIvaSugerida;

        await using var tx = cmd.Confirmar ? await db.Database.BeginTransactionAsync(ct) : null;
        var consulta = db.Productos
            .Where(p => db.ProductoCategorias.Any(pc => pc.ProductoId == p.Id && pc.CategoriaId == id && pc.EsPrincipal))
            .Where(p => (aplicaClave && p.ClaveProdServ == claveAnterior)
                || (aplicaObjeto && p.ObjetoImpuesto == objetoAnterior)
                || (aplicaTasa && p.TasaIva == tasaAnterior));
        var productos = cmd.Confirmar ? await consulta.ToListAsync(ct) : await consulta.AsNoTracking().ToListAsync(ct);

        int claves = 0, objetos = 0, tasas = 0, total = 0;
        foreach (var p in productos)
        {
            var cambiaClave = aplicaClave && p.ClaveProdServ == claveAnterior;
            var cambiaObjeto = aplicaObjeto && p.ObjetoImpuesto == objetoAnterior;
            // Con objeto 01 el producto no lleva tasa: ahí no se aplica (AplicarDatosSat la deja vacía).
            var objetoFinal = cambiaObjeto ? categoria.ObjetoImpuestoSugerido : p.ObjetoImpuesto;
            var cambiaTasa = aplicaTasa && p.TasaIva == tasaAnterior && objetoFinal != "01";
            claves += cambiaClave ? 1 : 0;
            objetos += cambiaObjeto ? 1 : 0;
            tasas += cambiaTasa ? 1 : 0;
            total += cambiaClave || cambiaObjeto || cambiaTasa ? 1 : 0;
            if (cmd.Confirmar)
            {
                p.AplicarDatosSat(
                    cambiaClave ? categoria.ClaveProdServSugerida : p.ClaveProdServ,
                    cambiaObjeto ? categoria.ObjetoImpuestoSugerido : p.ObjetoImpuesto,
                    cambiaTasa ? categoria.TasaIvaSugerida : p.TasaIva);
            }
        }

        if (tx is not null)
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        return TypedResults.Ok(new AplicarSatResultado(
            cmd.Confirmar,
            new Dictionary<string, int>
            {
                [CamposSat.ClaveProdServ] = claves,
                [CamposSat.ObjetoImpuesto] = objetos,
                [CamposSat.TasaIva] = tasas,
            },
            total));
    }

    private static void Editar(Categoria categoria, GuardarCategoria cmd)
    {
        var nombre = Normalizar.Texto(cmd.Nombre)!;
        categoria.Editar(
            nombre, Normalizar.Texto(cmd.Slug) ?? Texto.Slug(nombre), cmd.MostrarEnMenu && categoria.Activa,
            Normalizar.Digitos(cmd.ClaveProdServSugerida), cmd.UnidadMedidaSugeridaId,
            Normalizar.Texto(cmd.ObjetoImpuestoSugerido), cmd.TasaIvaSugerida);
    }

    private static CategoriaResponse Respuesta(Categoria c) => new(
        c.Id, c.Nombre, c.Slug, c.Orden, c.Activa, c.MostrarEnMenu, c.ClaveProdServSugerida, c.UnidadMedidaSugeridaId,
        c.ObjetoImpuestoSugerido, c.TasaIvaSugerida, Modificado(c));

    // ---------------- Métodos de pago ----------------

    private static void MapMetodos(RouteGroupBuilder metodos)
    {
        metodos.MapPut("/{clave}", async Task<IResult> (string clave, ConfigurarMetodo cmd, SitioDbContext db, CancellationToken ct) =>
        {
            if (MetodosPago.Parse(clave) is not { } c)
            {
                return ApiResults.NoEncontrado("Ese método de pago no existe.");
            }

            var todos = await db.MetodosPago.ToListAsync(ct);
            var metodo = todos.Single(m => m.Clave == c);

            if (!cmd.Activo && metodo.Activo && todos.Count(m => m.Activo) == 1)
            {
                throw new BusinessRuleException("ultimo_metodo_activo", "La tienda necesita al menos un método de pago activo.");
            }

            if (cmd.Activo && c == ClaveMetodoPago.Spei && (await db.StoreSettings.AsNoTracking().SingleAsync(ct)).SpeiClabe is null)
            {
                throw new BusinessRuleException("spei_sin_datos", "Captura banco, titular y CLABE antes de activar SPEI.");
            }

            if (c == ClaveMetodoPago.EfectivoDomicilio && cmd.VencimientoMinutos is not null)
            {
                return TypedResults.ValidationProblem(
                    new Dictionary<string, string[]> { ["vencimientoMinutos"] = ["El efectivo a domicilio no vence automáticamente."] },
                    title: "Hay datos por corregir.");
            }

            metodo.Configurar(cmd.Activo, c == ClaveMetodoPago.EfectivoDomicilio ? null : cmd.VencimientoMinutos ?? metodo.VencimientoMinutos);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(new MetodoPagoDto(MetodosPago.Clave(metodo.Clave), metodo.Nombre, metodo.Activo, metodo.VencimientoMinutos));
        }).WithValidation<ConfigurarMetodo>();
    }

    // ---------------- Auditoría ----------------

    /// <summary>
    /// Historial paginado, más reciente primero. ⚠️ Solo Administrador: el 403 para otros roles
    /// llega con SEC-007 (permisos); hoy la API aún no tiene autenticación.
    /// </summary>
    private static void MapAuditoria(RouteGroupBuilder auditoria)
    {
        auditoria.MapGet("/", async (string? entidad, string? id, DateTime? desde, int? pagina, int? tamano, SitioDbContext db, CancellationToken ct) =>
        {
            var (numero, size) = Paginacion.Normalizar(pagina, tamano);
            var consulta = db.AuditLog.AsNoTracking();
            if (Normalizar.Texto(entidad) is { } e)
            {
                consulta = consulta.Where(a => a.Entidad == e);
            }

            if (Normalizar.Texto(id) is { } entidadId)
            {
                consulta = consulta.Where(a => a.EntidadId == entidadId);
            }

            if (desde is { } d)
            {
                var utc = d.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : d.ToUniversalTime();
                consulta = consulta.Where(a => a.OcurridoAt >= utc);
            }

            var total = await consulta.CountAsync(ct);
            var items = await consulta.OrderByDescending(a => a.Id).Skip((numero - 1) * size).Take(size).ToListAsync(ct);
            return TypedResults.Ok(new Pagina<AuditoriaRenglon>(
                [.. items.Select(a => new AuditoriaRenglon(a.Id, a.Entidad, a.EntidadId, a.Accion.ToString().ToLowerInvariant(), a.Antes, a.Despues, a.Usuario, a.OcurridoAt))],
                total, numero, size));
        });
    }
}
