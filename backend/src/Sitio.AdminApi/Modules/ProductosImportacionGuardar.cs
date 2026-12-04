using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sitio.AdminApi.Errors;
using Sitio.Application.Catalogos;
using Sitio.Application.Common;
using Sitio.Domain.Productos;
using Sitio.Infrastructure.Persistence;
using static Sitio.Application.Catalogos.PlantillaProductos;

namespace Sitio.AdminApi.Modules;

/// <summary>
/// API-039: la importación que guarda (<c>POST /api/admin/products/import</c> sin <c>dryRun</c>).
/// Las filas válidas de la simulación se guardan en lotes de <see cref="TamanoLote"/>, una transacción por
/// lote y un savepoint por fila: si la BD rechaza una fila (p. ej. un nombre que otra persona acaba de
/// usar), se deshace solo esa y se reporta; las demás se guardan. Las filas sin SKU crean el producto
/// (borrador); las que traen SKU lo editan con las reglas del PUT (API-033). Las que piden
/// <c>publicado</c> se publican si están completas (API-034); si no, quedan como estaban y se avisa qué
/// falta (un producto nuevo no tiene imagen: se publica después de subirla, p. ej. con el ZIP de API-040).
/// La existencia inicial entra al A01 con un movimiento <c>entrada</c> y motivo «importación».
/// </summary>
public static partial class ProductosImportacion
{
    public const int TamanoLote = 50;

    public const string MotivoExistenciaInicial = "importación";

    private const string Savepoint = "fila_importacion";

    /// <summary>Campo de <see cref="ProductosEdicion.Faltantes"/> → columna de la plantilla (o texto, si no hay columna).</summary>
    private static readonly Dictionary<string, string> ColumnaPorFaltante = new(StringComparer.Ordinal)
    {
        ["precio"] = Precio,
        ["categoriaPrincipal"] = Categorias,
        ["claveProdServ"] = ClaveProdServ,
        ["unidadMedida"] = Unidad,
        ["objetoImpuesto"] = ObjetoImpuesto,
        ["imagenPrincipal"] = "imagen principal",
    };

    private static async Task<ResultadoImportacion> GuardarAsync(SitioDbContext db, ReporteImportacion reporte, List<FilaPreparada> preparadas,
        bool puedeExistencias, string usuario, TimeProvider reloj, CancellationToken ct)
    {
        var resultados = reporte.Filas.Where(f => !f.Valida)
            .Select(f => new FilaResultadoImportacion(f.Fila, "error", null, null, [], f.Errores))
            .ToList();

        foreach (var lote in preparadas.Chunk(TamanoLote))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            foreach (var fila in lote)
            {
                await tx.CreateSavepointAsync(Savepoint, ct);
                try
                {
                    // Cada fila revisa sus restricciones diferidas al final (las deja inmediatas); se vuelven a diferir aquí.
                    await db.Database.ExecuteSqlRawAsync("SET CONSTRAINTS ALL DEFERRED", ct);
                    resultados.Add(await GuardarFilaAsync(db, fila, puedeExistencias, usuario, reloj, ct));
                    await tx.ReleaseSavepointAsync(Savepoint, ct);
                }
                catch (Exception e) when (e is FilaRechazadaException or DbUpdateException or PostgresException)
                {
                    await tx.RollbackToSavepointAsync(Savepoint, ct);
                    db.ChangeTracker.Clear();
                    resultados.Add(new FilaResultadoImportacion(fila.Fila.Fila, "error", null, null, [], [ErrorDe(e)]));
                }
            }

            await tx.CommitAsync(ct);
            db.ChangeTracker.Clear();
        }

        resultados.Sort((a, b) => a.Fila.CompareTo(b.Fila));
        return new ResultadoImportacion(
            resultados.Count,
            resultados.Count(r => r.Resultado == "creado"),
            resultados.Count(r => r.Resultado == "actualizado"),
            resultados.Count(r => r.Estado == "publicado" && r.Resultado != "error"),
            resultados.Count(r => r.Resultado == "error"),
            resultados);
    }

    private static async Task<FilaResultadoImportacion> GuardarFilaAsync(SitioDbContext db, FilaPreparada fila, bool puedeExistencias,
        string usuario, TimeProvider reloj, CancellationToken ct)
    {
        var f = fila.Fila;
        var cmd = fila.Cmd;
        var avisos = new List<string>();
        var principalId = fila.CategoriaIds[0];
        var principal = await db.Categorias.AsNoTracking().SingleAsync(c => c.Id == principalId, ct);

        Producto producto;
        List<ProductoCategoria> actuales = [];
        List<ProductoMarca> marcasActuales = [];
        bool cambiaPrincipal;
        if (fila.ProductoId is { } id)
        {
            producto = await db.Productos.SingleAsync(p => p.Id == id, ct);
            actuales = await db.ProductoCategorias.Where(pc => pc.ProductoId == id).ToListAsync(ct);
            marcasActuales = await db.ProductoMarcas.Where(pm => pm.ProductoId == id).ToListAsync(ct);
            cambiaPrincipal = actuales.SingleOrDefault(a => a.EsPrincipal)?.CategoriaId != principalId;
        }
        else
        {
            var nombreNuevo = Normalizar.Texto(cmd.Nombre)!;
            producto = new Producto(nombreNuevo, await ProductosEndpoints.SlugLibreAsync(db, Sitio.Domain.Common.Texto.Slug(nombreNuevo), ct));
            db.Productos.Add(producto);
            cambiaPrincipal = true;
        }

        var clave = Normalizar.Texto(cmd.ClaveProdServ);
        var unidadId = cmd.UnidadMedidaId;
        var objeto = Normalizar.Texto(cmd.ObjetoImpuesto);
        var tasa = cmd.TasaIva;

        // D-38: la categoría principal (nueva) solo llena los datos SAT vacíos, igual que el PUT.
        if (cambiaPrincipal)
        {
            clave ??= principal.ClaveProdServSugerida;
            unidadId ??= principal.UnidadMedidaSugeridaId;
            objeto ??= principal.ObjetoImpuestoSugerido;
            if (tasa is null && objeto != "01")
            {
                tasa = principal.TasaIvaSugerida;
            }
        }

        if (objeto == "01")
        {
            tasa = null;
        }

        // RN-PR04, como el PUT: un producto publicado no puede quedar incompleto (salvo que la fila lo desactive).
        if (producto.Estado == EstadoProducto.Publicado && f.Estado != EstadoProducto.Inactivo)
        {
            var faltantes = ProductosEdicion.Faltantes(new Completitud
            {
                SinPrecio = cmd.Precio is null,
                SinCategoriaPrincipal = !principal.Activa,
                SinClaveProdServ = clave is null,
                SinUnidadMedida = unidadId is null,
                SinObjetoImpuesto = objeto is null,
                SinImagenPrincipal = !await db.ProductoImagenes.AnyAsync(i => i.ProductoId == producto.Id && i.EsPrincipal, ct),
            });
            if (faltantes.Count > 0)
            {
                throw Incompleto(faltantes);
            }
        }

        producto.Editar(Normalizar.Texto(cmd.Nombre)!, producto.Slug, Normalizar.Texto(cmd.CodigoBarras), Normalizar.Texto(cmd.DescripcionCorta),
            Normalizar.Texto(cmd.Descripcion), cmd.Precio, clave, unidadId, objeto, tasa, cmd.VenderEnLinea);
        if (f.Estado == EstadoProducto.Inactivo)
        {
            // Antes de guardar: así un producto publicado que se desactiva no choca con ck_producto_publicable.
            producto.Desactivar();
        }

        // Relaciones en dos pasos, como el PUT: el índice único no admite dos categorías principales a la vez.
        db.ProductoCategorias.RemoveRange(actuales.Where(a => !fila.CategoriaIds.Contains(a.CategoriaId)));
        foreach (var anterior in actuales.Where(a => a.EsPrincipal && a.CategoriaId != principalId && fila.CategoriaIds.Contains(a.CategoriaId)))
        {
            anterior.MarcarPrincipal(false);
        }

        db.ProductoMarcas.RemoveRange(marcasActuales.Where(a => !fila.MarcaIds.Contains(a.MarcaId)));
        await db.SaveChangesAsync(ct);

        foreach (var categoriaId in fila.CategoriaIds)
        {
            var existente = actuales.SingleOrDefault(a => a.CategoriaId == categoriaId);
            if (existente is null)
            {
                db.ProductoCategorias.Add(new ProductoCategoria(producto.Id, categoriaId, categoriaId == principalId));
            }
            else if (categoriaId == principalId && !existente.EsPrincipal)
            {
                existente.MarcarPrincipal(true);
            }
        }

        for (var i = 0; i < fila.MarcaIds.Count; i++)
        {
            var existente = marcasActuales.SingleOrDefault(a => a.MarcaId == fila.MarcaIds[i]);
            if (existente is null)
            {
                db.ProductoMarcas.Add(new ProductoMarca(producto.Id, fila.MarcaIds[i], i + 1));
            }
            else
            {
                existente.CambiarOrden(i + 1);
            }
        }

        await db.SaveChangesAsync(ct);

        await AplicarEstadoAsync(db, producto, f.Estado, avisos, reloj, ct);
        await db.SaveChangesAsync(ct);
        await ProductosEdicion.RevisarRestriccionesDiferidasAsync(db, ct);

        if (fila.AlmacenId is { } almacenId && f.ExistenciaInicial is { } cantidad)
        {
            if (puedeExistencias)
            {
                await db.Database.ExecuteSqlAsync(
                    $"SELECT fn_aplicar_movimiento({producto.Id}, {almacenId}, {"entrada"}, {cantidad}, {MotivoExistenciaInicial}, {usuario})", ct);
            }
            else
            {
                avisos.Add("La existencia inicial no se registró: hace falta el permiso para ajustar inventario.");
            }
        }

        return new FilaResultadoImportacion(f.Fila, fila.ProductoId is null ? "creado" : "actualizado", producto.Sku,
            ProductosEdicion.Estado(producto.Estado), avisos, []);
    }

    /// <summary>
    /// Estado que pide la fila. <c>publicado</c> publica si está completo (si no, se queda como estaba y se
    /// avisa); <c>inactivo</c> ya se aplicó antes de guardar; <c>borrador</c> solo aplica a productos nuevos.
    /// Un producto que ya estaba publicado no puede quedar incompleto con la edición (RN-PR04): esa fila se rechaza.
    /// </summary>
    private static async Task AplicarEstadoAsync(SitioDbContext db, Producto producto, EstadoProducto pedido, List<string> avisos,
        TimeProvider reloj, CancellationToken ct)
    {
        if (pedido == EstadoProducto.Inactivo)
        {
            return;
        }

        var faltantes = ProductosEdicion.Faltantes(await ProductosLista.Filas(db)
            .Where(x => x.Producto.Id == producto.Id).Select(x => x.Completitud).SingleAsync(ct));

        if (producto.Estado == EstadoProducto.Publicado)
        {
            if (faltantes.Count > 0)
            {
                throw Incompleto(faltantes);
            }

            if (pedido == EstadoProducto.Borrador)
            {
                avisos.Add("Un producto publicado no vuelve a borrador; sigue publicado.");
            }

            return;
        }

        if (pedido == EstadoProducto.Borrador)
        {
            if (producto.Estado == EstadoProducto.Inactivo)
            {
                avisos.Add("Un producto inactivo no vuelve a borrador; sigue inactivo.");
            }

            return;
        }

        if (faltantes.Count > 0)
        {
            avisos.Add($"No se publicó; falta: {string.Join(", ", ColumnasFaltantes(faltantes))}. Quedó como {ProductosEdicion.Estado(producto.Estado)}.");
            return;
        }

        producto.Publicar(reloj.GetUtcNow().UtcDateTime);
    }

    private static List<string> ColumnasFaltantes(IReadOnlyList<string> faltantes) => [.. faltantes.Select(c => ColumnaPorFaltante.GetValueOrDefault(c, c))];

    private static FilaRechazadaException Incompleto(IReadOnlyList<string> faltantes)
    {
        var columnas = ColumnasFaltantes(faltantes);
        return new FilaRechazadaException(columnas[0], $"Un producto publicado no puede quedar incompleto; falta: {string.Join(", ", columnas)}.");
    }

    private static ErrorImportacion ErrorDe(Exception e) => e switch
    {
        FilaRechazadaException r => new ErrorImportacion(r.Columna, r.Message),
        DbUpdateException u when DbConstraintErrors.From(u) is { Detail: { } detalle } => new ErrorImportacion(Columna(u.InnerException), detalle),
        PostgresException { ConstraintName: "ck_movimiento_precision" } =>
            new ErrorImportacion(ExistenciaInicial, "La existencia inicial tiene más decimales de los que permite la unidad del producto."),
        _ => new ErrorImportacion(Nombre, "La base de datos rechazó la fila; revisa sus datos."),
    };

    /// <summary>Columna a la que apunta una restricción conocida de producto (si no, el nombre).</summary>
    private static string Columna(Exception? e) => (e as PostgresException)?.ConstraintName switch
    {
        "ix_producto_codigo_barras" => CodigoBarras,
        "ck_producto_publicado_categoria" => Categorias,
        _ => Nombre,
    };

    /// <summary>Una fila que no se puede guardar por una regla que se revisa al guardar (no en la simulación).</summary>
    private sealed class FilaRechazadaException(string columna, string mensaje) : Exception(mensaje)
    {
        public string Columna { get; } = columna;
    }
}
