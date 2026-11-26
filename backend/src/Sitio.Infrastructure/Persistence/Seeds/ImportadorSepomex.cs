using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;
using Sitio.Domain.Sat;

namespace Sitio.Infrastructure.Persistence.Seeds;

/// <summary>
/// DB-010: importa el catálogo nacional de códigos postales de SEPOMEX (archivo "CPdescarga.txt",
/// separado por "|", en Latin-1). La primera línea es una leyenda y la segunda los encabezados
/// (<c>d_codigo|d_asenta|d_tipo_asenta|D_mnpio|d_estado|d_ciudad|…</c>); las columnas se toman por
/// nombre. La carga es idempotente: inserta lo nuevo y actualiza la ciudad y el estado de lo que
/// ya existe. Las colonias que SEPOMEX quite no se borran (pueden estar en direcciones de clientes).
/// </summary>
public static class ImportadorSepomex
{
    public sealed record Renglon(string Cp, string Asentamiento, string Tipo, string Municipio, string Estado, string? Ciudad);

    public sealed record Resultado(int Leidos, int Descartados, int Insertados, int Actualizados);

    /// <summary>Codificación del archivo oficial.</summary>
    public static Encoding Codificacion => Encoding.Latin1;

    private static readonly string[] Requeridas = ["d_codigo", "d_asenta", "d_tipo_asenta", "D_mnpio", "d_estado", "d_ciudad"];

    /// <summary>
    /// Lee el archivo. Renglones con CP que no sea de 5 dígitos o sin colonia, municipio o estado se
    /// descartan y se cuentan. Sin encabezado reconocible → <see cref="FormatException"/>.
    /// </summary>
    public static (IReadOnlyList<Renglon> Renglones, int Descartados) Parsear(TextReader lector)
    {
        ArgumentNullException.ThrowIfNull(lector);
        Dictionary<string, int>? columnas = null;
        var renglones = new List<Renglon>();
        var vistos = new HashSet<(string, string, string, string)>();
        var descartados = 0;
        string? linea;
        while ((linea = lector.ReadLine()) is not null)
        {
            var partes = linea.Split('|');
            if (columnas is null)
            {
                if (partes.Length > 5 && partes[0].Trim() == "d_codigo")
                {
                    columnas = partes.Select((p, i) => (p.Trim(), i)).ToDictionary(x => x.Item1, x => x.i, StringComparer.Ordinal);
                    var faltan = Requeridas.Where(r => !columnas.ContainsKey(r)).ToList();
                    if (faltan.Count > 0)
                    {
                        throw new FormatException($"Al archivo le faltan las columnas: {string.Join(", ", faltan)}.");
                    }
                }

                continue;
            }

            if (string.IsNullOrWhiteSpace(linea))
            {
                continue;
            }

            string? Campo(string nombre) =>
                columnas[nombre] < partes.Length ? Texto(partes[columnas[nombre]]) : null;

            var cp = Campo("d_codigo");
            var asentamiento = Campo("d_asenta");
            var tipo = Campo("d_tipo_asenta");
            var municipio = Campo("D_mnpio");
            var estado = Campo("d_estado");
            if (cp is not { Length: 5 } || !cp.All(char.IsAsciiDigit) || asentamiento is null || tipo is null || municipio is null || estado is null
                || asentamiento.Length > CodigoPostal.AsentamientoMaxLength || municipio.Length > CodigoPostal.MunicipioMaxLength)
            {
                descartados++;
                continue;
            }

            if (vistos.Add((cp, asentamiento, tipo, municipio)))
            {
                renglones.Add(new Renglon(cp, asentamiento, Recortar(tipo, CodigoPostal.TipoMaxLength), municipio,
                    Recortar(estado, CodigoPostal.EstadoMaxLength), Campo("d_ciudad") is { } c ? Recortar(c, CodigoPostal.CiudadMaxLength) : null));
            }
        }

        if (columnas is null)
        {
            throw new FormatException("No se encontró el renglón de encabezados (d_codigo|d_asenta|…). ¿Es el archivo de SEPOMEX en formato texto?");
        }

        return (renglones, descartados);
    }

    /// <summary>Carga los renglones en una tabla temporal con COPY y los fusiona en <c>codigo_postal</c>.</summary>
    public static async Task<Resultado> ImportarAsync(SitioDbContext db, IReadOnlyList<Renglon> renglones, int descartados, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(renglones);
        var cn = (NpgsqlConnection)db.Database.GetDbConnection();
        var abierta = cn.State == System.Data.ConnectionState.Open;
        if (!abierta)
        {
            await cn.OpenAsync(ct).ConfigureAwait(false);
        }

        // ON COMMIT DROP necesita una transacción que abarque la carga y la fusión: se usa la del
        // contexto si hay una (pruebas) o una propia.
        var externa = db.Database.CurrentTransaction?.GetDbTransaction() as NpgsqlTransaction;
        var tx = externa ?? await cn.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            var r = await CargarYFusionarAsync(cn, tx, renglones, ct).ConfigureAwait(false);
            if (externa is null)
            {
                await tx.CommitAsync(ct).ConfigureAwait(false);
            }

            return r with { Descartados = descartados };
        }
        finally
        {
            if (externa is null)
            {
                await tx.DisposeAsync().ConfigureAwait(false);
            }

            if (!abierta)
            {
                await cn.CloseAsync().ConfigureAwait(false);
            }
        }
    }

    private static async Task<Resultado> CargarYFusionarAsync(NpgsqlConnection cn, NpgsqlTransaction tx,
        IReadOnlyList<Renglon> renglones, CancellationToken ct)
    {
        await using (var crear = new NpgsqlCommand(
            "CREATE TEMP TABLE IF NOT EXISTS sepomex_carga (cp text, asentamiento text, tipo text, municipio text, estado text, ciudad text) ON COMMIT DROP; " +
            "TRUNCATE sepomex_carga;",
            cn, tx))
        {
            await crear.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        await using (var copia = await cn.BeginBinaryImportAsync(
            "COPY sepomex_carga (cp, asentamiento, tipo, municipio, estado, ciudad) FROM STDIN (FORMAT BINARY)", ct).ConfigureAwait(false))
        {
            foreach (var r in renglones)
            {
                await copia.StartRowAsync(ct).ConfigureAwait(false);
                await copia.WriteAsync(r.Cp, NpgsqlDbType.Text, ct).ConfigureAwait(false);
                await copia.WriteAsync(r.Asentamiento, NpgsqlDbType.Text, ct).ConfigureAwait(false);
                await copia.WriteAsync(r.Tipo, NpgsqlDbType.Text, ct).ConfigureAwait(false);
                await copia.WriteAsync(r.Municipio, NpgsqlDbType.Text, ct).ConfigureAwait(false);
                await copia.WriteAsync(r.Estado, NpgsqlDbType.Text, ct).ConfigureAwait(false);
                if (r.Ciudad is null)
                {
                    await copia.WriteNullAsync(ct).ConfigureAwait(false);
                }
                else
                {
                    await copia.WriteAsync(r.Ciudad, NpgsqlDbType.Text, ct).ConfigureAwait(false);
                }
            }

            await copia.CompleteAsync(ct).ConfigureAwait(false);
        }

        // xmax = 0 distingue las filas insertadas de las actualizadas en un INSERT … ON CONFLICT.
        await using var fusion = new NpgsqlCommand(
            """
            WITH r AS (
                INSERT INTO codigo_postal (cp, asentamiento, tipo_asentamiento, municipio, estado, ciudad)
                SELECT cp, asentamiento, tipo, municipio, estado, ciudad FROM sepomex_carga
                ON CONFLICT (cp, asentamiento, tipo_asentamiento, municipio)
                DO UPDATE SET estado = EXCLUDED.estado, ciudad = EXCLUDED.ciudad
                 WHERE (codigo_postal.estado, codigo_postal.ciudad) IS DISTINCT FROM (EXCLUDED.estado, EXCLUDED.ciudad)
                RETURNING (xmax = 0) AS nuevo)
            SELECT count(*) FILTER (WHERE nuevo), count(*) FILTER (WHERE NOT nuevo) FROM r
            """, cn, tx);
        await using var lector = await fusion.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await lector.ReadAsync(ct).ConfigureAwait(false);
        return new Resultado(renglones.Count, 0, (int)lector.GetInt64(0), (int)lector.GetInt64(1));
    }

    private static string? Texto(string valor)
    {
        var t = string.Join(' ', valor.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return t.Length == 0 ? null : t;
    }

    private static string Recortar(string valor, int maximo) => valor.Length <= maximo ? valor : valor[..maximo];
}
