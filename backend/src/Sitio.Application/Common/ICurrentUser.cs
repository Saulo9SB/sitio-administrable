namespace Sitio.Application.Common;

/// <summary>Usuario que ejecuta la operación actual.</summary>
public interface ICurrentUser
{
    /// <summary>Nombre del usuario autenticado, o <c>null</c> si es un proceso de sistema.</summary>
    string? UserName { get; }
}

/// <summary>Implementación para procesos sin usuario (tareas programadas, migraciones, pruebas).</summary>
public sealed class SystemCurrentUser : ICurrentUser
{
    public string? UserName => null;
}
