using FluentValidation;

namespace Sitio.AdminApi.Errors;

/// <summary>
/// Filtro de endpoint que valida el argumento <typeparamref name="T"/> con su <see cref="IValidator{T}"/>
/// y responde 400 con errors{campo:[mensajes]} antes de ejecutar el endpoint.
/// Uso: <c>group.MapPost("/productos", ...).WithValidation&lt;CrearProducto&gt;();</c>
/// </summary>
public sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var argument = context.Arguments.OfType<T>().FirstOrDefault();
        if (argument is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Falta el cuerpo de la petición.");
        }

        var result = await validator.ValidateAsync(argument, context.HttpContext.RequestAborted).ConfigureAwait(false);
        if (!result.IsValid)
        {
            var problem = ApiErrors.ValidationProblem(result.Errors);
            return TypedResults.ValidationProblem(problem.Errors, title: problem.Title);
        }

        return await next(context).ConfigureAwait(false);
    }
}

public static class AdminEndpoints
{
    /// <summary>Prefijo de todos los endpoints de administración.</summary>
    public const string Prefix = "/api/admin";

    /// <summary>Grupo raíz /api/admin. Los módulos (contenido, productos...) agregan sus rutas aquí.</summary>
    public static RouteGroupBuilder MapAdminApi(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGroup(Prefix).WithTags("admin");

    /// <summary>Valida el cuerpo de tipo <typeparamref name="T"/> antes de ejecutar el endpoint.</summary>
    public static RouteHandlerBuilder WithValidation<T>(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<ValidationFilter<T>>();
}
