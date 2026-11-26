using System.Text.Json;
using System.Text.Json.Nodes;

namespace Sitio.Integration.Tests.Database;

/// <summary>
/// QA-009: las vistas públicas (y la función de búsqueda) que lee Nuxt coinciden columna por columna
/// y tipo por tipo con <c>public-web/server/contrato-bd.json</c>. Renombrar o cambiar el tipo de una
/// columna en una migración hace fallar CI hasta que se actualice el contrato y el sitio.
/// Para regenerar el archivo tras un cambio intencional: <c>SITIO_ACTUALIZAR_CONTRATO=1 dotnet test --filter ContratoVistasPublicas</c>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class ContratoVistasPublicasTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private static readonly JsonSerializerOptions Formato = new() { WriteIndented = true };

    private static string RutaContrato()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "public-web", "server")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "public-web", "server", "contrato-bd.json");
    }

    private const string ConsultaVistas =
        "SELECT coalesce(jsonb_object_agg(v.table_name, v.columnas ORDER BY v.table_name), '{}')::text FROM (" +
        "  SELECT table_name, jsonb_object_agg(column_name, " +
        "         CASE WHEN data_type = 'USER-DEFINED' OR data_type = 'ARRAY' THEN udt_name ELSE data_type END ORDER BY ordinal_position) AS columnas" +
        "    FROM information_schema.columns" +
        "   WHERE table_schema = current_schema() AND table_name LIKE 'v\\_public\\_%'" +
        "   GROUP BY table_name) v";

    private const string ConsultaFunciones =
        "SELECT coalesce(jsonb_object_agg(p.proname, pg_get_function_result(p.oid) ORDER BY p.proname), '{}')::text" +
        "  FROM pg_proc p WHERE p.pronamespace = current_schema()::regnamespace AND p.proname LIKE 'fn\\_public\\_%'";

    [Fact]
    public Task Public_views_match_the_site_contract() => InRollbackAsync(async sql =>
    {
        var actual = new JsonObject
        {
            ["vistas"] = JsonNode.Parse(await sql.ScalarAsync<string>(ConsultaVistas)),
            ["funciones"] = JsonNode.Parse(await sql.ScalarAsync<string>(ConsultaFunciones)),
        };
        var ruta = RutaContrato();

        if (Environment.GetEnvironmentVariable("SITIO_ACTUALIZAR_CONTRATO") == "1")
        {
            await File.WriteAllTextAsync(ruta, actual.ToJsonString(Formato).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n");
        }

        var esperado = JsonNode.Parse(await File.ReadAllTextAsync(ruta))!;
        var diferencias = Diferencias(esperado, actual).ToList();
        Assert.True(diferencias.Count == 0,
            "Las vistas públicas ya no coinciden con public-web/server/contrato-bd.json:\n" + string.Join('\n', diferencias));
    });

    private static IEnumerable<string> Diferencias(JsonNode esperado, JsonNode actual)
    {
        foreach (var grupo in new[] { "vistas", "funciones" })
        {
            var e = esperado[grupo]!.AsObject();
            var a = actual[grupo]!.AsObject();
            foreach (var (nombre, valor) in e)
            {
                if (!a.ContainsKey(nombre))
                {
                    yield return $"- falta {nombre}";
                    continue;
                }

                if (valor is JsonObject columnas)
                {
                    var reales = a[nombre]!.AsObject();
                    foreach (var (columna, tipo) in columnas)
                    {
                        var real = reales[columna]?.GetValue<string>();
                        if (real is null)
                        {
                            yield return $"- {nombre}.{columna}: ya no existe";
                        }
                        else if (real != tipo!.GetValue<string>())
                        {
                            yield return $"- {nombre}.{columna}: era {tipo}, ahora es {real}";
                        }
                    }

                    foreach (var (columna, _) in reales.Where(c => !columnas.ContainsKey(c.Key)))
                    {
                        yield return $"- {nombre}.{columna}: columna nueva fuera del contrato";
                    }
                }
                else if (valor!.GetValue<string>() != a[nombre]!.GetValue<string>())
                {
                    yield return $"- {nombre}: la firma cambió a {a[nombre]}";
                }
            }

            foreach (var (nombre, _) in a.Where(x => !e.ContainsKey(x.Key)))
            {
                yield return $"- {nombre}: nueva, fuera del contrato";
            }
        }
    }
}
