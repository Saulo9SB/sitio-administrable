namespace Sitio.Domain.Common;

/// <summary>
/// Una regla de negocio impide la operación (p. ej. "producto sin precio no se publica").
/// La API la convierte en 409 Conflict con <see cref="Code"/> para que el cliente decida qué mostrar.
/// </summary>
public class BusinessRuleException : Exception
{
    public BusinessRuleException(string code, string message)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
    }

    public BusinessRuleException()
        : this("regla_de_negocio", "La operación no cumple una regla de negocio.")
    {
    }

    public BusinessRuleException(string message)
        : this("regla_de_negocio", message)
    {
    }

    public BusinessRuleException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = "regla_de_negocio";
    }

    /// <summary>Código estable en snake_case, p. ej. <c>producto_sin_precio</c>.</summary>
    public string Code { get; }
}
