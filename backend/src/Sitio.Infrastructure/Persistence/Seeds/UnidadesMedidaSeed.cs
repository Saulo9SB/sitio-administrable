using System.Text;

namespace Sitio.Infrastructure.Persistence.Seeds;

public static class UnidadesMedidaSeed
{
    public static string UpsertSql()
    {
        var filas = new (string Clave, string Nombre, string Abrev, string? Plural, string Sat, bool Decimales, short Dec, decimal Min, decimal Inc)[]
        {
            ("PZA", "Pieza", "pza", "Piezas", "H87", false, 0, 1m, 1m),
            ("MT", "Metro", "m", "Metros", "MTR", true, 2, 0.5m, 0.5m),
            ("KG", "Kilogramo", "kg", "Kilogramos", "KGM", true, 3, 0.250m, 0.250m),
            ("LT", "Litro", "L", "Litros", "LTR", true, 2, 0.5m, 0.5m),
            ("CJA", "Caja", "caja", "Cajas", "XBX", false, 0, 1m, 1m),
            ("ROL", "Rollo", "rollo", "Rollos", "XRO", false, 0, 1m, 1m),
        };
        var sql = new StringBuilder();
        foreach (var x in filas)
        {
            var plural = x.Plural is null ? "NULL" : $"'{x.Plural}'";
            sql.Append("INSERT INTO unidad_medida ");
            sql.Append("(id,clave,nombre,abreviatura,nombre_plural,clave_unidad_sat,acepta_decimales,decimales,cantidad_minima,incremento,activa,created_at,updated_at,updated_by) VALUES (");
            sql.Append(System.Globalization.CultureInfo.InvariantCulture, $"md5('unidad_medida:{x.Clave}')::uuid,'{x.Clave}','{x.Nombre}','{x.Abrev}',{plural},'{x.Sat}',{(x.Decimales ? "TRUE" : "FALSE")},{x.Dec},'{x.Min.ToString(System.Globalization.CultureInfo.InvariantCulture)}','{x.Inc.ToString(System.Globalization.CultureInfo.InvariantCulture)}',TRUE,now(),now(),'system') ");
            sql.Append("ON CONFLICT (clave) DO UPDATE SET nombre=EXCLUDED.nombre, abreviatura=EXCLUDED.abreviatura, nombre_plural=EXCLUDED.nombre_plural, clave_unidad_sat=EXCLUDED.clave_unidad_sat, acepta_decimales=EXCLUDED.acepta_decimales, decimales=EXCLUDED.decimales, cantidad_minima=EXCLUDED.cantidad_minima, incremento=EXCLUDED.incremento, activa=TRUE, updated_at=now(), updated_by='system';\n");
        }
        return sql.ToString();
    }
}
