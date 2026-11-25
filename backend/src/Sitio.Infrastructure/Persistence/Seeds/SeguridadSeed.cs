using System.Globalization;
using System.Text;
using Sitio.Domain.Seguridad;

namespace Sitio.Infrastructure.Persistence.Seeds;

/// <summary>
/// Permisos (lista fija del código) y roles de fábrica (07 §5, D-44). El Administrador no lleva
/// permisos marcados: ve todo por ser de sistema. Los demás roles son editables por el negocio;
/// la semilla nunca pisa lo que el negocio cambió (solo inserta lo que falta).
/// </summary>
public static class SeguridadSeed
{
    public static readonly IReadOnlyList<(string Nombre, string[] Permisos)> RolesDeFabrica =
    [
        ("Encargado",
        [
            Permisos.PedidosVer, Permisos.PedidosGestionar, Permisos.PedidosMarcarPagado,
            Permisos.InventarioVer, Permisos.InventarioAjustar, Permisos.ClientesVer, Permisos.ClientesEditar,
            Permisos.ProductosVer, Permisos.ProductosEditar,
        ]),
        ("Vendedor", [Permisos.PedidosVer, Permisos.PedidosGestionar, Permisos.ClientesVer, Permisos.ProductosVer]),
        ("Almacenista", [Permisos.ProductosVer, Permisos.InventarioVer, Permisos.InventarioAjustar]),
    ];

    /// <summary>Id estable de un rol de fábrica: igual en todos los ambientes.</summary>
    public static string IdRol(string nombre) => $"md5('rol:' || {Literal(nombre.ToLowerInvariant())})::uuid";

    public static string UpsertSql()
    {
        var sql = new StringBuilder();
        sql.AppendLine("INSERT INTO permiso (clave, descripcion) VALUES");
        sql.AppendLine(string.Join(",\n", Permisos.Todos.Select(p => $"({Literal(p.Clave)}, {Literal(p.Descripcion)})")));
        sql.AppendLine("ON CONFLICT (clave) DO UPDATE SET descripcion = EXCLUDED.descripcion;");

        sql.AppendLine("INSERT INTO rol (id, nombre, es_sistema, activo, created_at, updated_at, updated_by) VALUES");
        var roles = new[] { (Rol.Administrador, true) }.Concat(RolesDeFabrica.Select(r => (r.Nombre, false)));
        sql.AppendLine(string.Join(",\n", roles.Select(r =>
            $"({IdRol(r.Item1)}, {Literal(r.Item1)}, {(r.Item2 ? "TRUE" : "FALSE")}, TRUE, now(), now(), 'system')")));
        sql.AppendLine("ON CONFLICT (id) DO NOTHING;");

        sql.AppendLine("INSERT INTO rol_permiso (rol_id, permiso) VALUES");
        sql.AppendLine(string.Join(",\n", RolesDeFabrica.SelectMany(r => r.Permisos.Select(p => $"({IdRol(r.Nombre)}, {Literal(p)})"))));
        sql.AppendLine("ON CONFLICT DO NOTHING;");
        return sql.ToString();
    }

    private static string Literal(string value) =>
        string.Create(CultureInfo.InvariantCulture, $"'{value.Replace("'", "''", StringComparison.Ordinal)}'");
}
