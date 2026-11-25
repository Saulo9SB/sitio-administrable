using System.Globalization;
using System.Text;

namespace Sitio.Infrastructure.Persistence.Seeds;

/// <summary>
/// Semilla de c_RegimenFiscal, c_UsoCFDI y su compatibilidad (DB-008).
/// <para>
/// Fuente: catálogo de CFDI 4.0 del SAT (catCFDI). Los regímenes y sus banderas física/moral
/// vienen del documento 04 del proyecto; los usos y la compatibilidad se transcribieron de la
/// columna "Régimen Fiscal Receptor" de c_UsoCFDI. <b>Verificar contra la versión vigente del
/// catálogo antes de producción</b> (ver backend/README.md).
/// </para>
/// <para>
/// <see cref="UpsertSql"/> es idempotente: inserta lo nuevo, actualiza descripciones/banderas y
/// quita compatibilidades que ya no estén en la lista. Cuando el SAT publique cambios, se editan
/// estas listas y se crea una migración que vuelva a ejecutar <see cref="UpsertSql"/>.
/// </para>
/// </summary>
public static class CatalogosSatSeed
{
    public const string Version = "CFDI 4.0 — transcripción 2026-11-24 (pendiente de verificar contra catCFDI vigente)";

    public static readonly IReadOnlyList<(string Clave, string Descripcion, bool Fisica, bool Moral)> Regimenes =
    [
        ("601", "General de Ley Personas Morales", false, true),
        ("603", "Personas Morales con Fines no Lucrativos", false, true),
        ("605", "Sueldos y Salarios e Ingresos Asimilados a Salarios", true, false),
        ("606", "Arrendamiento", true, false),
        ("607", "Régimen de Enajenación o Adquisición de Bienes", true, false),
        ("608", "Demás ingresos", true, false),
        ("610", "Residentes en el Extranjero sin Establecimiento Permanente en México", true, true),
        ("611", "Ingresos por Dividendos (socios y accionistas)", true, false),
        ("612", "Personas Físicas con Actividades Empresariales y Profesionales", true, false),
        ("614", "Ingresos por intereses", true, false),
        ("615", "Régimen de los ingresos por obtención de premios", true, false),
        ("616", "Sin obligaciones fiscales", true, false),
        ("620", "Sociedades Cooperativas de Producción que optan por diferir sus ingresos", false, true),
        ("621", "Incorporación Fiscal", true, false),
        ("622", "Actividades Agrícolas, Ganaderas, Silvícolas y Pesqueras", false, true),
        ("623", "Opcional para Grupos de Sociedades", false, true),
        ("624", "Coordinados", false, true),
        ("625", "Régimen de las Actividades Empresariales con ingresos a través de Plataformas Tecnológicas", true, false),
        ("626", "Régimen Simplificado de Confianza", true, true),
    ];

    // Grupos de regímenes receptores según c_UsoCFDI.
    private static readonly string[] Empresariales = ["601", "603", "606", "612", "620", "621", "622", "623", "624", "625", "626"];
    private static readonly string[] Deducciones = ["605", "606", "607", "608", "611", "612", "614", "615", "625"];
    private static readonly string[] Todos = ["601", "603", "605", "606", "607", "608", "610", "611", "612", "614", "615", "616", "620", "621", "622", "623", "624", "625", "626"];
    private static readonly string[] Nomina = ["605"];

    public static readonly IReadOnlyList<(string Clave, string Descripcion, bool Fisica, bool Moral, string[] Regimenes)> Usos =
    [
        ("G01", "Adquisición de mercancías", true, true, Empresariales),
        ("G02", "Devoluciones, descuentos o bonificaciones", true, true, Empresariales),
        ("G03", "Gastos en general", true, true, Empresariales),
        ("I01", "Construcciones", true, true, Empresariales),
        ("I02", "Mobiliario y equipo de oficina por inversiones", true, true, Empresariales),
        ("I03", "Equipo de transporte", true, true, Empresariales),
        ("I04", "Equipo de computo y accesorios", true, true, Empresariales),
        ("I05", "Dados, troqueles, moldes, matrices y herramental", true, true, Empresariales),
        ("I06", "Comunicaciones telefónicas", true, true, Empresariales),
        ("I07", "Comunicaciones satelitales", true, true, Empresariales),
        ("I08", "Otra maquinaria y equipo", true, true, Empresariales),
        ("D01", "Honorarios médicos, dentales y gastos hospitalarios", true, false, Deducciones),
        ("D02", "Gastos médicos por incapacidad o discapacidad", true, false, Deducciones),
        ("D03", "Gastos funerales", true, false, Deducciones),
        ("D04", "Donativos", true, false, Deducciones),
        ("D05", "Intereses reales efectivamente pagados por créditos hipotecarios (casa habitación)", true, false, Deducciones),
        ("D06", "Aportaciones voluntarias al SAR", true, false, Deducciones),
        ("D07", "Primas por seguros de gastos médicos", true, false, Deducciones),
        ("D08", "Gastos de transportación escolar obligatoria", true, false, Deducciones),
        ("D09", "Depósitos en cuentas para el ahorro, primas que tengan como base planes de pensiones", true, false, Deducciones),
        ("D10", "Pagos por servicios educativos (colegiaturas)", true, false, Deducciones),
        ("S01", "Sin efectos fiscales", true, true, Todos),
        ("CP01", "Pagos", true, true, Todos),
        ("CN01", "Nómina", true, false, Nomina),
    ];

    /// <summary>SQL idempotente que deja las tres tablas exactamente con el contenido de esta clase.</summary>
    public static string UpsertSql()
    {
        var sql = new StringBuilder();

        sql.AppendLine("INSERT INTO sat_regimen_fiscal (clave, descripcion, aplica_fisica, aplica_moral) VALUES");
        sql.AppendLine(string.Join(",\n", Regimenes.Select(r => Row(r.Clave, r.Descripcion, r.Fisica, r.Moral))));
        sql.AppendLine("ON CONFLICT (clave) DO UPDATE SET descripcion = EXCLUDED.descripcion, aplica_fisica = EXCLUDED.aplica_fisica, aplica_moral = EXCLUDED.aplica_moral;");

        sql.AppendLine("INSERT INTO sat_uso_cfdi (clave, descripcion, aplica_fisica, aplica_moral) VALUES");
        sql.AppendLine(string.Join(",\n", Usos.Select(u => Row(u.Clave, u.Descripcion, u.Fisica, u.Moral))));
        sql.AppendLine("ON CONFLICT (clave) DO UPDATE SET descripcion = EXCLUDED.descripcion, aplica_fisica = EXCLUDED.aplica_fisica, aplica_moral = EXCLUDED.aplica_moral;");

        var pares = Usos.SelectMany(u => u.Regimenes.Select(r => $"({Literal(r)}, {Literal(u.Clave)})")).ToList();
        var valores = string.Join(",\n", pares);
        sql.AppendLine("INSERT INTO sat_regimen_fiscal_uso_cfdi (regimen_fiscal_clave, uso_cfdi_clave) VALUES");
        sql.AppendLine(valores);
        sql.AppendLine("ON CONFLICT DO NOTHING;");
        sql.AppendLine("DELETE FROM sat_regimen_fiscal_uso_cfdi WHERE (regimen_fiscal_clave, uso_cfdi_clave) NOT IN (VALUES");
        sql.AppendLine(valores);
        sql.AppendLine(");");

        return sql.ToString();
    }

    private static string Row(string clave, string descripcion, bool fisica, bool moral) =>
        string.Create(CultureInfo.InvariantCulture, $"({Literal(clave)}, {Literal(descripcion)}, {(fisica ? "TRUE" : "FALSE")}, {(moral ? "TRUE" : "FALSE")})");

    private static string Literal(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
