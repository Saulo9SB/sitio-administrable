namespace Sitio.AdminApi.Errors;

/// <summary>Respuestas de error comunes en formato ProblemDetails.</summary>
public static class ApiResults
{
    /// <summary>404 con un mensaje que el admin puede mostrar.</summary>
    public static IResult NoEncontrado(string detalle) =>
        TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "No encontrado.", detail: detalle);
}
