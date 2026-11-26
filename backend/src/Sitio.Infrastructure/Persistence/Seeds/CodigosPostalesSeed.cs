using System.Text;

namespace Sitio.Infrastructure.Persistence.Seeds;

/// <summary>
/// DB-010: semilla mínima de códigos postales para desarrollo y pruebas (zona centro de León, Gto.).
/// El catálogo completo de SEPOMEX (~145 mil asentamientos) se carga con
/// <c>dotnet run --project src/Sitio.AdminApi -- importar-sepomex --archivo CPdescarga.txt</c>.
/// </summary>
public static class CodigosPostalesSeed
{
    public const string Version = "Semilla mínima 2026-11-26; el catálogo completo se importa del archivo de SEPOMEX";

    public static readonly IReadOnlyList<(string Cp, string Asentamiento, string Tipo, string Municipio, string Estado, string? Ciudad)> Renglones =
    [
        ("37000", "León de los Aldama Centro", "Colonia", "León", "Guanajuato", "León de los Aldama"),
        ("37000", "Barrio Arriba", "Barrio", "León", "Guanajuato", "León de los Aldama"),
        ("37020", "Bellavista", "Colonia", "León", "Guanajuato", "León de los Aldama"),
        ("37150", "Jardines del Moral", "Colonia", "León", "Guanajuato", "León de los Aldama"),
        ("01000", "San Ángel", "Colonia", "Álvaro Obregón", "Ciudad de México", "Ciudad de México"),
    ];

    public static string UpsertSql()
    {
        static string Esc(string v) => v.Replace("'", "''", StringComparison.Ordinal);
        var sql = new StringBuilder();
        sql.AppendLine("INSERT INTO codigo_postal (cp, asentamiento, tipo_asentamiento, municipio, estado, ciudad) VALUES");
        sql.AppendLine(string.Join(",\n", Renglones.Select(r =>
            $"('{r.Cp}', '{Esc(r.Asentamiento)}', '{Esc(r.Tipo)}', '{Esc(r.Municipio)}', '{Esc(r.Estado)}', {(r.Ciudad is null ? "NULL" : $"'{Esc(r.Ciudad)}'")})")));
        sql.AppendLine("ON CONFLICT (cp, asentamiento, tipo_asentamiento, municipio) DO UPDATE SET estado = EXCLUDED.estado, ciudad = EXCLUDED.ciudad;");
        return sql.ToString();
    }
}
