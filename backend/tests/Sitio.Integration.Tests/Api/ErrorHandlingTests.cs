using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Sitio.AdminApi.Errors;
using Sitio.Domain.Common;

namespace Sitio.Integration.Tests.Api;

/// <summary>API-001: formato de errores con ProblemDetails.</summary>
[Trait("Category", "Api")]
public class ErrorHandlingTests
{
    private const string SecretoInterno = "Host=db-interna;Password=no-debe-salir";

    public sealed record CrearPrueba(string? Nombre, decimal Precio, DireccionPrueba? Direccion);

    public sealed record DireccionPrueba(string? CodigoPostal);

    public sealed class CrearPruebaValidator : AbstractValidator<CrearPrueba>
    {
        public CrearPruebaValidator()
        {
            RuleFor(x => x.Nombre).NotEmpty().WithMessage("Es obligatorio.");
            RuleFor(x => x.Nombre).MaximumLength(10).WithMessage("Máximo 10 caracteres.");
            RuleFor(x => x.Precio).GreaterThan(0).WithMessage("Debe ser mayor que cero.");
            RuleFor(x => x.Direccion!.CodigoPostal).Length(5).When(x => x.Direccion is not null).WithMessage("Debe tener 5 dígitos.");
        }
    }

    private static AdminApiFactory CreateFactory() => new(new Dictionary<string, string?>
    {
        ["ConnectionStrings:Sitio"] = AdminApiFactory.UnusedConnectionString,
    })
    {
        ExtraServices = services => services.AddScoped<IValidator<CrearPrueba>, CrearPruebaValidator>(),
        TestEndpoints = endpoints =>
        {
            var admin = endpoints.MapAdminApi();
            admin.MapPost("/pruebas", (CrearPrueba body) => TypedResults.Created("/api/admin/pruebas/1", body))
                .WithValidation<CrearPrueba>();
            admin.MapGet("/pruebas/regla", IResult () =>
                throw new BusinessRuleException("producto_sin_precio", "El producto no tiene precio."));
            admin.MapGet("/pruebas/falla", IResult () =>
                throw new InvalidOperationException("Fallo de conexión: " + SecretoInterno));
        },
    };

    [Fact]
    public async Task Validation_errors_return_400_with_errors_by_field()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateHttpsClient();

        using var response = await client.PostAsJsonAsync(
            new Uri("/api/admin/pruebas", UriKind.Relative),
            new CrearPrueba("", -1, new DireccionPrueba("123")));
        var body = await ReadProblemAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var errors = body.GetProperty("errors");
        Assert.Equal("Es obligatorio.", errors.GetProperty("nombre")[0].GetString());
        Assert.Equal("Debe ser mayor que cero.", errors.GetProperty("precio")[0].GetString());
        Assert.Equal("Debe tener 5 dígitos.", errors.GetProperty("direccion.codigoPostal")[0].GetString());
        Assert.True(body.TryGetProperty("correlationId", out _));
    }

    [Fact]
    public async Task Valid_body_reaches_the_endpoint()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateHttpsClient();

        using var response = await client.PostAsJsonAsync(
            new Uri("/api/admin/pruebas", UriKind.Relative), new CrearPrueba("Martillo", 150m, null));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Business_rule_returns_409_with_code()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateHttpsClient();

        using var response = await client.GetAsync(new Uri("/api/admin/pruebas/regla", UriKind.Relative));
        var body = await ReadProblemAsync(response);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("producto_sin_precio", body.GetProperty("code").GetString());
        Assert.Equal("El producto no tiene precio.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Unhandled_exception_returns_500_without_internal_details()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateHttpsClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/pruebas/falla");
        request.Headers.Add("X-Correlation-Id", "soporte-42");

        using var response = await client.SendAsync(request);
        var raw = await response.Content.ReadAsStringAsync();
        var body = JsonDocument.Parse(raw).RootElement;

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("Ocurrió un error inesperado.", body.GetProperty("title").GetString());
        Assert.Equal("soporte-42", body.GetProperty("correlationId").GetString());
        Assert.DoesNotContain(SecretoInterno, raw, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", raw, StringComparison.Ordinal); // sin stack trace
        // El detalle sí queda en el log, ligado al mismo correlation id.
        var log = await factory.Logs.WaitForAsync(e => e.Exception is InvalidOperationException);
        Assert.Equal("\"soporte-42\"", log.Properties["CorrelationId"].ToString());
    }

    [Fact]
    public async Task Malformed_json_returns_400_problem()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateHttpsClient();
        using var content = new StringContent("{ nombre: ", System.Text.Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(new Uri("/api/admin/pruebas", UriKind.Relative), content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Unknown_route_returns_404_problem()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateHttpsClient();

        using var response = await client.GetAsync(new Uri("/api/admin/no-existe", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("Nombre", "nombre")]
    [InlineData("Direccion.CodigoPostal", "direccion.codigoPostal")]
    [InlineData("Items[0].Cantidad", "items[0].cantidad")]
    [InlineData("", "")]
    public void Field_names_are_camel_case_paths(string input, string expected) =>
        Assert.Equal(expected, ApiErrors.ToCamelCasePath(input));

    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }
}
