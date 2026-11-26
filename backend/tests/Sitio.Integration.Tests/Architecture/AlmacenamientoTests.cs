using System.Net;
using System.Text;
using Amazon.S3;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Sitio.Application.Common;
using Sitio.Infrastructure.Almacenamiento;

namespace Sitio.Integration.Tests.Architecture;

/// <summary>API-015: almacenamiento local (sustituto de R2 en desarrollo), claves y reintentos.</summary>
[Trait("Category", "Unit")]
public sealed class AlmacenamientoTests : IDisposable
{
    private readonly string raiz = Path.Combine(Path.GetTempPath(), "sitio-alm-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(raiz))
        {
            Directory.Delete(raiz, recursive: true);
        }
    }

    private static MemoryStream Contenido(string texto = "imagen") => new(Encoding.UTF8.GetBytes(texto));

    [Fact]
    public async Task Local_storage_uploads_and_deletes_by_key()
    {
        var local = new AlmacenamientoLocal(raiz);
        var clave = ClavesAlmacenamiento.Nueva("productos");
        await local.SubirAsync(Contenido(), clave, "image/webp");
        Assert.Equal("imagen", await File.ReadAllTextAsync(local.Ruta(clave)));

        await local.BorrarAsync(clave);
        Assert.False(File.Exists(local.Ruta(clave)));
        await local.BorrarAsync(clave); // borrar lo que no existe no falla
    }

    [Fact]
    public void Keys_are_unique_per_version_and_cannot_escape_the_folder()
    {
        var a = ClavesAlmacenamiento.Nueva("home");
        var b = ClavesAlmacenamiento.Nueva("home");
        Assert.NotEqual(a, b);
        Assert.StartsWith("home/", a, StringComparison.Ordinal);

        Assert.True(ClavesAlmacenamiento.ClaveValida("productos/ab12-800.webp"));
        foreach (var mala in new[] { "../secreto", "/abs", "a//b", "Mayus/x", "a/", "x/../y", "", "a b" })
        {
            Assert.False(ClavesAlmacenamiento.ClaveValida(mala), mala);
        }

        Assert.Throws<ArgumentException>(() => new AlmacenamientoLocal(raiz).Ruta("../fuera"));
    }

    private sealed class Falla(int veces, Func<Exception> error) : IAlmacenamiento
    {
        public int Intentos { get; private set; }

        public List<string> Recibido { get; } = [];

        public async Task SubirAsync(Stream contenido, string clave, string contentType, CancellationToken ct = default)
        {
            Intentos++;
            using var lector = new StreamReader(contenido, leaveOpen: true);
            Recibido.Add(await lector.ReadToEndAsync(ct));
            if (Intentos <= veces)
            {
                throw error();
            }
        }

        public Task BorrarAsync(string clave, CancellationToken ct = default)
        {
            Intentos++;
            return Intentos <= veces ? throw error() : Task.CompletedTask;
        }
    }

    private static AlmacenamientoConReintentos ConReintentos(IAlmacenamiento interno) =>
        new(interno, [TimeSpan.Zero, TimeSpan.Zero], NullLogger<AlmacenamientoConReintentos>.Instance);

    [Fact]
    public async Task Network_errors_are_retried_and_the_content_is_sent_whole_each_time()
    {
        var interno = new Falla(2, () => new HttpRequestException("red caída"));
        await ConReintentos(interno).SubirAsync(Contenido("abc"), "home/x", "image/webp");
        Assert.Equal(3, interno.Intentos);
        Assert.All(interno.Recibido, r => Assert.Equal("abc", r));
    }

    [Fact]
    public async Task After_three_attempts_a_typed_exception_is_thrown()
    {
        var interno = new Falla(5, () => new AmazonS3Exception("servicio", Amazon.Runtime.ErrorType.Receiver, "InternalError", "id", HttpStatusCode.ServiceUnavailable));
        var e = await Assert.ThrowsAsync<AlmacenamientoException>(() => ConReintentos(interno).BorrarAsync("home/x"));
        Assert.Equal(3, interno.Intentos);
        Assert.True(e.Transitoria);
    }

    [Fact]
    public async Task Permanent_errors_are_not_retried()
    {
        var interno = new Falla(5, () => new AmazonS3Exception("sin permiso", Amazon.Runtime.ErrorType.Sender, "AccessDenied", "id", HttpStatusCode.Forbidden));
        var e = await Assert.ThrowsAsync<AlmacenamientoException>(() => ConReintentos(interno).SubirAsync(Contenido(), "home/x", "image/webp"));
        Assert.Equal(1, interno.Intentos);
        Assert.False(e.Transitoria);
    }

    [Fact]
    public void Provider_is_chosen_by_configuration()
    {
        IServiceProvider Proveedor(Dictionary<string, string?> valores)
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
            return new ServiceCollection().AddLogging().AddAlmacenamiento(config).BuildServiceProvider();
        }

        Assert.IsType<AlmacenamientoConReintentos>(Proveedor(new() { ["Almacenamiento:RutaLocal"] = raiz }).GetRequiredService<IAlmacenamiento>());
        Assert.Throws<InvalidOperationException>(() => Proveedor(new() { ["Almacenamiento:Proveedor"] = "r2" }));
        Assert.Throws<InvalidOperationException>(() => Proveedor(new() { ["Almacenamiento:Proveedor"] = "ftp" }));
    }
}
