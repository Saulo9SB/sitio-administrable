using System.Globalization;
using System.Text;

namespace Sitio.Infrastructure.Persistence.Seeds;

/// <summary>
/// Paletas predefinidas del sistema de diseño (DB-047). Son las mismas de
/// <c>packages/tema/src/paletas.ts</c>; una prueba compara ambas listas para que no se separen.
/// </summary>
public static class TemaSeed
{
    public const string ClaveBase = "base";

    public static readonly IReadOnlyList<(string Clave, string Nombre, string Marca, string Acento)> Paletas =
    [
        (ClaveBase, "Base", "#1d4f80", "#dd620b"),
        ("ferreteria", "Ferretería", "#1d4f80", "#dd620b"),
        ("floreria", "Florería", "#2e6a4f", "#e2577a"),
        ("dulceria", "Dulcería", "#9c1f55", "#1f9e86"),
    ];

    /// <summary>
    /// SQL idempotente: crea o actualiza las predefinidas (el id sale de la clave, así es igual en
    /// todos los ambientes) y crea la configuración apuntando a Base si no existe. Nunca toca la
    /// paleta que el negocio eligió ni sus colores personalizados.
    /// </summary>
    public static string UpsertSql()
    {
        var sql = new StringBuilder();
        sql.AppendLine("INSERT INTO paleta_tema (id, clave, nombre, color_marca, color_acento, es_predefinida, orden, created_at, updated_at, updated_by) VALUES");
        sql.AppendLine(string.Join(",\n", Paletas.Select((p, i) => string.Create(
            CultureInfo.InvariantCulture,
            $"(md5('paleta_tema:' || {Literal(p.Clave)})::uuid, {Literal(p.Clave)}, {Literal(p.Nombre)}, {Literal(p.Marca)}, {Literal(p.Acento)}, TRUE, {i}, now(), now(), 'system')"))));
        sql.AppendLine("ON CONFLICT (clave) DO UPDATE SET nombre = EXCLUDED.nombre, color_marca = EXCLUDED.color_marca,");
        sql.AppendLine("    color_acento = EXCLUDED.color_acento, es_predefinida = TRUE, orden = EXCLUDED.orden;");
        sql.AppendLine("INSERT INTO tema_configuracion (id, paleta_id, created_at, updated_at, updated_by)");
        sql.AppendLine(CultureInfo.InvariantCulture, $"SELECT 1, id, now(), now(), 'system' FROM paleta_tema WHERE clave = {Literal(ClaveBase)}");
        sql.AppendLine("ON CONFLICT (id) DO NOTHING;");
        return sql.ToString();
    }

    private static string Literal(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
