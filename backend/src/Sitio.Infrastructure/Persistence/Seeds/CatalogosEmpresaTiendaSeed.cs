using System.Globalization;
using System.Text;
using Sitio.Domain.Tienda;

namespace Sitio.Infrastructure.Persistence.Seeds;

/// <summary>Semillas de régimen capital (DB-011) y de la configuración de tienda (DB-026).</summary>
public static class CatalogosEmpresaTiendaSeed
{
    public static readonly IReadOnlyList<(string Abreviatura, string Descripcion)> RegimenesCapital =
    [
        ("S.A. de C.V.", "Sociedad Anónima de Capital Variable"),
        ("S. de R.L. de C.V.", "Sociedad de Responsabilidad Limitada de Capital Variable"),
        ("S.A.P.I. de C.V.", "Sociedad Anónima Promotora de Inversión de Capital Variable"),
        ("S.C.", "Sociedad Civil"),
        ("A.C.", "Asociación Civil"),
    ];

    /// <summary>RN-T06: tarjeta 30 min, mostrador 24 h, domicilio sin vencimiento, SPEI 24 h.</summary>
    public static readonly IReadOnlyList<(ClaveMetodoPago Clave, string Nombre, int? Vencimiento, bool Activo)> MetodosPago =
    [
        (ClaveMetodoPago.Tarjeta, "Tarjeta (Mercado Pago)", 30, false),
        (ClaveMetodoPago.EfectivoMostrador, "Efectivo en mostrador", 24 * 60, true),
        (ClaveMetodoPago.EfectivoDomicilio, "Efectivo a domicilio", null, false),
        (ClaveMetodoPago.Spei, "Transferencia SPEI", 24 * 60, false),
    ];

    /// <summary>Id estable por abreviatura: el mismo en todos los ambientes. Nunca pisa cambios del negocio.</summary>
    public static string RegimenCapitalSql()
    {
        var sql = new StringBuilder();
        sql.AppendLine("INSERT INTO regimen_capital (id, abreviatura, descripcion, activo, orden, created_at, updated_at, updated_by) VALUES");
        sql.AppendLine(string.Join(",\n", RegimenesCapital.Select((r, i) => string.Create(
            CultureInfo.InvariantCulture,
            $"(md5('regimen_capital:' || {Literal(r.Abreviatura)})::uuid, {Literal(r.Abreviatura)}, {Literal(r.Descripcion)}, TRUE, {i}, now(), now(), 'system')"))));
        sql.AppendLine("ON CONFLICT (id) DO NOTHING;");
        return sql.ToString();
    }

    /// <summary>
    /// Tienda abierta, sin datos SPEI. Solo el efectivo en mostrador arranca activo: tarjeta, SPEI y
    /// domicilio necesitan antes credenciales, CLABE o zonas de entrega.
    /// </summary>
    public static string TiendaSql()
    {
        var sql = new StringBuilder();
        sql.AppendLine("INSERT INTO store_settings (id, tienda_abierta, umbral_pocas_existencias, limite_pedidos_por_ip, created_at, updated_at, updated_by)");
        sql.AppendLine("VALUES (1, TRUE, 5, 20, now(), now(), 'system') ON CONFLICT (id) DO NOTHING;");
        sql.AppendLine("INSERT INTO metodo_pago (clave, nombre, activo, vencimiento_minutos, orden, created_at, updated_at, updated_by) VALUES");
        sql.AppendLine(string.Join(",\n", MetodosPago.Select((m, i) => string.Create(
            CultureInfo.InvariantCulture,
            $"({Literal(SnakeCaseEnumConverter<ClaveMetodoPago>.ToDb(m.Clave))}, {Literal(m.Nombre)}, {(m.Activo ? "TRUE" : "FALSE")}, {(m.Vencimiento?.ToString(CultureInfo.InvariantCulture) ?? "NULL")}, {i}, now(), now(), 'system')"))));
        sql.AppendLine("ON CONFLICT (clave) DO NOTHING;");
        return sql.ToString();
    }

    private static string Literal(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
