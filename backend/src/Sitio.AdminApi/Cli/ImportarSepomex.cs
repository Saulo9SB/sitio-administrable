using Sitio.Infrastructure.Persistence;
using Sitio.Infrastructure.Persistence.Seeds;

namespace Sitio.AdminApi.Cli;

/// <summary>
/// DB-010: carga o actualiza el catálogo de códigos postales desde el archivo de SEPOMEX.
/// <code>dotnet run --project src/Sitio.AdminApi -- importar-sepomex --archivo C:\descargas\CPdescarga.txt</code>
/// Descarga: correosdemexico.gob.mx → "Consulta Códigos Postales" → descargar el catálogo completo en
/// formato TXT. Se puede repetir: no duplica filas.
/// </summary>
public static class ImportarSepomex
{
    public const string Comando = "importar-sepomex";

    public const string Uso = "Uso: dotnet run --project src/Sitio.AdminApi -- importar-sepomex --archivo <ruta a CPdescarga.txt>";

    public static bool EsComando(string[] args) => args.Length > 0 && args[0] == Comando;

    public static async Task<int> EjecutarAsync(string[] args, IServiceProvider services, TextWriter salida)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(salida);

        var i = Array.IndexOf(args, "--archivo");
        var ruta = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        if (string.IsNullOrWhiteSpace(ruta))
        {
            await salida.WriteLineAsync(Uso).ConfigureAwait(false);
            return SeedAdmin.UsoIncorrecto;
        }

        if (!File.Exists(ruta))
        {
            await salida.WriteLineAsync($"No existe el archivo {ruta}.").ConfigureAwait(false);
            return SeedAdmin.UsoIncorrecto;
        }

        try
        {
            using var lector = new StreamReader(ruta, ImportadorSepomex.Codificacion);
            var (renglones, descartados) = ImportadorSepomex.Parsear(lector);
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
            var r = await ImportadorSepomex.ImportarAsync(db, renglones, descartados).ConfigureAwait(false);
            await salida.WriteLineAsync(
                $"Leídos {r.Leidos}, nuevos {r.Insertados}, actualizados {r.Actualizados}, descartados {r.Descartados}.").ConfigureAwait(false);
            return SeedAdmin.Ok;
        }
        catch (FormatException e)
        {
            await salida.WriteLineAsync(e.Message).ConfigureAwait(false);
            return SeedAdmin.Error;
        }
    }
}
