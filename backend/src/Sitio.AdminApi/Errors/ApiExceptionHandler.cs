using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Sitio.Domain.Common;

namespace Sitio.AdminApi.Errors;

/// <summary>
/// Convierte excepciones en respuestas ProblemDetails (API-001):
/// validación → 400 con errors{campo:[mensajes]}; regla de negocio → 409 con code;
/// cualquier otra → 500 genérico, sin mensaje ni stack trace (el detalle solo va al log).
/// </summary>
public sealed partial class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        ProblemDetails problem;
        switch (exception)
        {
            case ValidationException validation:
                problem = ApiErrors.ValidationProblem(validation.Errors);
                break;

            case BusinessRuleException business:
                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "La operación no se puede completar.",
                    Detail = business.Message,
                    Extensions = { ["code"] = business.Code },
                };
                break;

            case Microsoft.EntityFrameworkCore.DbUpdateException dbUpdate when DbConstraintErrors.From(dbUpdate) is { } conflict:
                problem = conflict;
                break;

            case BadHttpRequestException badRequest:
                problem = new ProblemDetails
                {
                    Status = badRequest.StatusCode,
                    Title = "La petición no es válida.",
                    Detail = "Revisa el formato del cuerpo y los parámetros.",
                };
                break;

            default:
                LogUnhandled(logger, exception, httpContext.Request.Method, httpContext.Request.Path);
                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "Ocurrió un error inesperado.",
                    Detail = "Intenta de nuevo. Si el problema continúa, comparte el código de seguimiento con soporte.",
                };
                break;
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        }).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Error no controlado en {Method} {Path}")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string method, string path);
}

/// <summary>Formato común de errores de la API.</summary>
public static class ApiErrors
{
    /// <summary>
    /// 400 con <c>errors</c> agrupados por campo en camelCase (como el JSON de la petición):
    /// <c>{"errors":{"nombre":["Es obligatorio."]}}</c>.
    /// </summary>
    public static HttpValidationProblemDetails ValidationProblem(IEnumerable<ValidationFailure> failures)
    {
        ArgumentNullException.ThrowIfNull(failures);

        var errors = failures
            .GroupBy(f => ToCamelCasePath(f.PropertyName), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).Distinct(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);

        return new HttpValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Hay datos por corregir.",
        };
    }

    /// <summary>"Direccion.CodigoPostal" → "direccion.codigoPostal"; "Items[0].Cantidad" → "items[0].cantidad".</summary>
    public static string ToCamelCasePath(string? propertyName) =>
        string.IsNullOrEmpty(propertyName)
            ? string.Empty
            : string.Join('.', propertyName.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
