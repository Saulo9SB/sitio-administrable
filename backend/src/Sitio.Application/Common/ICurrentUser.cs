namespace Sitio.Application.Common;

/// <summary>Usuario que ejecuta la operación actual.</summary>
public interface ICurrentUser
{
    /// <summary>Nombre del usuario autenticado, o <c>null</c> si es un proceso de sistema.</summary>
    string? UserName { get; }
}

/// <summary>
/// SEC-009: sucursal a la que se limitan las consultas del usuario actual. <c>null</c> = sin filtro
/// (Administrador, o procesos de sistema como migraciones, tareas programadas y pruebas).
/// </summary>
public interface IFiltroSucursal
{
    Guid? SucursalId { get; }
}

/// <summary>Sin filtro: procesos de sistema.</summary>
public sealed class SinFiltroSucursal : IFiltroSucursal
{
    public Guid? SucursalId => null;
}

/// <summary>Implementación para procesos sin usuario (tareas programadas, migraciones, pruebas).</summary>
public sealed class SystemCurrentUser : ICurrentUser
{
    public string? UserName => null;
}
