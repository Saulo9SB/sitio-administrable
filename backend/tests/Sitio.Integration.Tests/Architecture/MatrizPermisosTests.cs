using Sitio.AdminApi.Security;
using Sitio.Domain.Seguridad;
using Sitio.Infrastructure.Persistence.Seeds;

namespace Sitio.Integration.Tests.Architecture;

/// <summary>DOC-003: docs/matriz-permisos.md coincide con la semilla de roles y con la tabla de rutas.</summary>
[Trait("Category", "Architecture")]
public class MatrizPermisosTests
{
    private static string Documento()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "docs", "matriz-permisos.md")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir.FullName, "docs", "matriz-permisos.md"));
    }

    [Fact]
    public void Role_table_matches_the_seed()
    {
        var filas = Documento().Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.StartsWith("| ", StringComparison.Ordinal) && Permisos.Todos.Any(p => l.StartsWith($"| {p.Clave} |", StringComparison.Ordinal)))
            .ToDictionary(l => l.Split('|')[1].Trim(), l => l.Split('|')[2..5].Select(c => c.Trim() == "✓").ToArray());

        Assert.Equal(Permisos.Todos.Select(p => p.Clave).Order(), filas.Keys.Order());
        string[] roles = ["Encargado", "Vendedor", "Almacenista"];
        foreach (var (permiso, marcas) in filas)
        {
            for (var i = 0; i < roles.Length; i++)
            {
                var enSemilla = SeguridadSeed.RolesDeFabrica.Single(r => r.Nombre == roles[i]).Permisos.Contains(permiso);
                Assert.True(enSemilla == marcas[i], $"{roles[i]} / {permiso}: documento {marcas[i]}, semilla {enSemilla}");
            }
        }
    }

    [Fact]
    public void Every_route_rule_is_documented()
    {
        var doc = Documento();
        foreach (var (prefijo, lectura, escritura) in PermisosPorRuta.Reglas)
        {
            var ruta = prefijo["/api/admin".Length..];
            var fila = doc.Split('\n').FirstOrDefault(l => l.Contains($"`{ruta}`", StringComparison.Ordinal) || l.Contains($"`{ruta}` (", StringComparison.Ordinal));
            Assert.True(fila is not null, $"La ruta {ruta} no está en docs/matriz-permisos.md");
            Assert.Contains(lectura, fila, StringComparison.Ordinal);
            Assert.Contains(escritura, fila, StringComparison.Ordinal);
        }
    }
}
