using System.Text;

namespace Sitio.Infrastructure.Persistence.Seeds;

/// <summary>Semilla mínima verificable para DB-009. Los catálogos oficiales completos deben cargarse mediante la utilidad de importación antes de producción.</summary>
public static class CatalogosClaveSatSeed
{
    public const string Version = "Semilla operativa inicial 2026-11-25; pendiente de archivo oficial SAT vigente";

    public static readonly IReadOnlyList<(string Clave, string Nombre, string? Simbolo)> Unidades =
    [
        ("H87", "Pieza", "pza"), ("MTR", "Metro", "m"), ("KGM", "Kilogramo", "kg"),
        ("LTR", "Litro", "L"), ("XBX", "Caja", "caja"), ("XPK", "Paquete", "paq"),
        ("PR", "Par", "par"), ("XRO", "Rollo", "rollo"), ("E48", "Servicio", "serv")
    ];

    public static readonly IReadOnlyList<(string Clave, string Descripcion)> Productos =
    [
        ("27111600", "Herramientas manuales"), ("31161500", "Tornillos"),
        ("26121500", "Cable eléctrico"), ("31161501", "Clavos"),
        ("43201500", "Herramientas eléctricas")
    ];

    public static string UpsertSql()
    {
        var sql = new StringBuilder();
        sql.AppendLine("INSERT INTO sat_clave_unidad (clave,nombre,simbolo,activa) VALUES");
        sql.AppendLine(string.Join(",\n", Unidades.Select(x => $"('{Esc(x.Clave)}','{Esc(x.Nombre)}',{(x.Simbolo is null ? "NULL" : "'" + Esc(x.Simbolo) + "'")},TRUE)")));
        sql.AppendLine("ON CONFLICT (clave) DO UPDATE SET nombre=EXCLUDED.nombre, simbolo=EXCLUDED.simbolo, activa=TRUE;");
        sql.AppendLine("INSERT INTO sat_clave_prod_serv (clave,descripcion,activa) VALUES");
        sql.AppendLine(string.Join(",\n", Productos.Select(x => $"('{Esc(x.Clave)}','{Esc(x.Descripcion)}',TRUE)")));
        sql.AppendLine("ON CONFLICT (clave) DO UPDATE SET descripcion=EXCLUDED.descripcion, activa=TRUE;");
        return sql.ToString();
    }

    private static string Esc(string value) => value.Replace("'", "''", StringComparison.Ordinal);
}
