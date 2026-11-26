namespace Sitio.Integration.Tests.Architecture;

/// <summary>
/// SEC-009: saltarse el filtro por sucursal (<c>IgnoreQueryFilters</c>) solo se permite en código
/// marcado como revisado: el comentario "SEC-009: revisado" en la misma línea o en la anterior.
/// </summary>
[Trait("Category", "Architecture")]
public class IgnoreQueryFiltersTests
{
    [Fact]
    public void IgnoreQueryFilters_is_only_used_in_reviewed_code()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Sitio.Infrastructure")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var sinMarca = Directory.EnumerateFiles(Path.Combine(dir.FullName, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f =>
            {
                var lineas = File.ReadAllLines(f);
                return lineas.Select((l, i) => (Archivo: f, Linea: i + 1, Texto: l, Anterior: i > 0 ? lineas[i - 1] : ""))
                    .Where(x => x.Texto.Contains(".IgnoreQueryFilters(", StringComparison.Ordinal)
                        && !x.Texto.Contains("SEC-009: revisado", StringComparison.Ordinal)
                        && !x.Anterior.Contains("SEC-009: revisado", StringComparison.Ordinal));
            })
            .Select(x => $"{Path.GetFileName(x.Archivo)}:{x.Linea}")
            .ToList();

        Assert.True(sinMarca.Count == 0, "IgnoreQueryFilters sin la marca \"SEC-009: revisado\": " + string.Join(", ", sinMarca));
    }
}
