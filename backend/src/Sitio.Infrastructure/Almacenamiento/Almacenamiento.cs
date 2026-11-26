using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sitio.Application.Common;

namespace Sitio.Infrastructure.Almacenamiento;

/// <summary>Sección <c>Almacenamiento</c> de la configuración.</summary>
public sealed class OpcionesAlmacenamiento
{
    /// <summary><c>local</c> (desarrollo, por omisión) o <c>r2</c>.</summary>
    public string Proveedor { get; set; } = "local";

    /// <summary>Carpeta para el proveedor local. Relativa al directorio de trabajo.</summary>
    public string RutaLocal { get; set; } = ".almacenamiento";

    /// <summary>R2: <c>https://&lt;cuenta&gt;.r2.cloudflarestorage.com</c>.</summary>
    public string? R2Endpoint { get; set; }

    public string? R2Bucket { get; set; }

    /// <summary>R2: llaves del token acotado al bucket (INF-013). Van en user-secrets o en el gestor de secretos.</summary>
    public string? R2AccessKeyId { get; set; }

    public string? R2SecretAccessKey { get; set; }

    /// <summary>Esperas entre intentos (3 intentos en total).</summary>
    public IReadOnlyList<TimeSpan> Esperas { get; set; } = [TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1)];
}

/// <summary>Desarrollo y pruebas: guarda en una carpeta local con la misma clave que tendría en R2.</summary>
public sealed class AlmacenamientoLocal(string raiz) : IAlmacenamiento
{
    private readonly string raiz = Path.GetFullPath(raiz);

    public string Ruta(string clave)
    {
        if (!ClavesAlmacenamiento.ClaveValida(clave))
        {
            throw new ArgumentException($"Clave inválida: {clave}", nameof(clave));
        }

        return Path.Combine(raiz, clave.Replace('/', Path.DirectorySeparatorChar));
    }

    public async Task SubirAsync(Stream contenido, string clave, string contentType, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        var ruta = Ruta(clave);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        var temporal = ruta + ".subiendo";
        await using (var destino = File.Create(temporal))
        {
            await contenido.CopyToAsync(destino, ct).ConfigureAwait(false);
        }

        File.Move(temporal, ruta, overwrite: true);
    }

    public Task BorrarAsync(string clave, CancellationToken ct = default)
    {
        File.Delete(Ruta(clave));
        return Task.CompletedTask;
    }
}

/// <summary>Producción: Cloudflare R2 con la API compatible con S3.</summary>
public sealed class AlmacenamientoR2(IAmazonS3 s3, string bucket) : IAlmacenamiento
{
    public async Task SubirAsync(Stream contenido, string clave, string contentType, CancellationToken ct = default)
    {
        if (!ClavesAlmacenamiento.ClaveValida(clave))
        {
            throw new ArgumentException($"Clave inválida: {clave}", nameof(clave));
        }

        await s3.PutObjectAsync(new PutObjectRequest
        {
            BucketName = bucket,
            Key = clave,
            InputStream = contenido,
            AutoCloseStream = false,
            ContentType = contentType,
            // Las claves son únicas por versión: el archivo nunca cambia.
            Headers = { CacheControl = "public, max-age=31536000, immutable" },
            // R2 no admite las sumas de comprobación por partes del SDK nuevo.
            DisablePayloadSigning = true,
        }, ct).ConfigureAwait(false);
    }

    public Task BorrarAsync(string clave, CancellationToken ct = default) =>
        s3.DeleteObjectAsync(new DeleteObjectRequest { BucketName = bucket, Key = clave }, ct);
}

/// <summary>
/// Reintenta 3 veces con espera creciente las fallas de red o del servicio (5xx, 429) y al final
/// lanza <see cref="AlmacenamientoException"/>. Las fallas permanentes (403, clave inválida) no se
/// reintentan. Para reintentar, el contenido debe poder rebobinarse.
/// </summary>
public sealed partial class AlmacenamientoConReintentos(IAlmacenamiento interno, IReadOnlyList<TimeSpan> esperas, ILogger<AlmacenamientoConReintentos> log,
    TimeProvider? reloj = null) : IAlmacenamiento
{
    private readonly TimeProvider reloj = reloj ?? TimeProvider.System;

    public Task SubirAsync(Stream contenido, string clave, string contentType, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        var inicio = contenido.CanSeek ? contenido.Position : 0;
        return ConReintentosAsync("subir", clave, async () =>
        {
            if (contenido.CanSeek)
            {
                contenido.Position = inicio;
            }

            await interno.SubirAsync(contenido, clave, contentType, ct).ConfigureAwait(false);
        }, contenido.CanSeek, ct);
    }

    public Task BorrarAsync(string clave, CancellationToken ct = default) =>
        ConReintentosAsync("borrar", clave, () => interno.BorrarAsync(clave, ct), true, ct);

    private async Task ConReintentosAsync(string operacion, string clave, Func<Task> accion, bool repetible, CancellationToken ct)
    {
        for (var intento = 1; ; intento++)
        {
            try
            {
                await accion().ConfigureAwait(false);
                return;
            }
            catch (Exception e) when (e is not OperationCanceledException && e is not ArgumentException)
            {
                var transitoria = EsTransitoria(e);
                if (!transitoria || !repetible || intento > esperas.Count)
                {
                    throw new AlmacenamientoException(
                        $"No se pudo {operacion} el archivo {clave} tras {intento} intento(s).", transitoria, e);
                }

                LogReintento(log, operacion, clave, intento, e.Message);
                await Task.Delay(esperas[intento - 1], reloj, ct).ConfigureAwait(false);
            }
        }
    }

    public static bool EsTransitoria(Exception e) => e switch
    {
        AmazonServiceException s => (int)s.StatusCode >= 500 || s.StatusCode == HttpStatusCode.TooManyRequests || s.StatusCode == 0,
        AmazonClientException => true,
        HttpRequestException or IOException or TimeoutException => true,
        _ => false,
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Almacenamiento: falló {Operacion} {Clave} (intento {Intento}), se reintenta: {Error}")]
    private static partial void LogReintento(ILogger logger, string operacion, string clave, int intento, string error);
}

public static class AlmacenamientoServicios
{
    /// <summary>Registra <see cref="IAlmacenamiento"/> según <c>Almacenamiento:Proveedor</c>, siempre con reintentos.</summary>
    public static IServiceCollection AddAlmacenamiento(this IServiceCollection services, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        var opciones = configuracion.GetSection("Almacenamiento").Get<OpcionesAlmacenamiento>() ?? new OpcionesAlmacenamiento();
        IAlmacenamiento Interno() => opciones.Proveedor.ToLowerInvariant() switch
        {
            "local" => new AlmacenamientoLocal(opciones.RutaLocal),
            "r2" => new AlmacenamientoR2(
                new AmazonS3Client(
                    new BasicAWSCredentials(
                        opciones.R2AccessKeyId ?? throw new InvalidOperationException("Falta Almacenamiento:R2AccessKeyId."),
                        opciones.R2SecretAccessKey ?? throw new InvalidOperationException("Falta Almacenamiento:R2SecretAccessKey.")),
                    new AmazonS3Config
                    {
                        ServiceURL = opciones.R2Endpoint ?? throw new InvalidOperationException("Falta Almacenamiento:R2Endpoint."),
                        ForcePathStyle = true,
                        AuthenticationRegion = "auto",
                    }),
                opciones.R2Bucket ?? throw new InvalidOperationException("Falta Almacenamiento:R2Bucket.")),
            var otro => throw new InvalidOperationException($"Almacenamiento:Proveedor desconocido: {otro} (usa local o r2)."),
        };

        var interno = Interno();
        services.AddSingleton(opciones);
        services.AddSingleton<IAlmacenamiento>(sp => new AlmacenamientoConReintentos(
            interno, opciones.Esperas, sp.GetRequiredService<ILogger<AlmacenamientoConReintentos>>(), sp.GetService<TimeProvider>()));
        services.AddScoped<ProcesadorImagenes>();
        return services;
    }
}
