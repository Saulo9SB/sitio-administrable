using Sitio.Domain.Common;

namespace Sitio.Domain.Empresas;

/// <summary>
/// Sucursal de una empresa (DB-013, doc 04 §3 y 07 §8). Al insertarla, la BD crea su almacén
/// principal A01 en la misma transacción (DB-014). El encargado se liga a usuarios en DB-016.
/// </summary>
[Auditado]
public sealed class Sucursal : AuditableEntity
{
    public const int AbreviaturaMaxLength = 10;
    public const int NombreMaxLength = 100;
    public const int DireccionMaxLength = 200;
    public const int TelefonoLength = 10;
    public const int HorarioMaxLength = 200;
    public const int MapaUrlMaxLength = 500;

    public Sucursal(Guid empresaId, string abreviatura, string nombre)
    {
        EmpresaId = empresaId;
        Abreviatura = abreviatura;
        Nombre = nombre;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid EmpresaId { get; private set; }

    /// <summary>Mayúsculas y números, única dentro de la empresa: <c>CENTRO</c>.</summary>
    public string Abreviatura { get; private set; }

    /// <summary>Único dentro de la empresa.</summary>
    public string Nombre { get; private set; }

    public string? Direccion { get; private set; }

    public string? Telefono { get; private set; }

    public string? Horario { get; private set; }

    public string? MapaUrl { get; private set; }

    public string? CodigoPostal { get; private set; }

    /// <summary>Usuario del admin activo y asignado a esta sucursal (D-24). La FK llega con DB-016.</summary>
    public Guid? EncargadoId { get; private set; }

    public bool Activa { get; private set; } = true;

    public void Editar(string abreviatura, string nombre, string? direccion, string? telefono, string? horario,
        string? mapaUrl, string? codigoPostal, Guid? encargadoId)
    {
        Abreviatura = abreviatura;
        Nombre = nombre;
        Direccion = direccion;
        Telefono = telefono;
        Horario = horario;
        MapaUrl = mapaUrl;
        CodigoPostal = codigoPostal;
        EncargadoId = encargadoId;
    }

    /// <summary>API-013: una sucursal inactiva no aparece en el sitio ni recibe pedidos.</summary>
    public void CambiarEstado(bool activa) => Activa = activa;
}

/// <summary>
/// Almacén de una sucursal (DB-014, doc 04 §4). El principal siempre es el A01: lo crea la BD al
/// dar de alta la sucursal y un trigger lo protege (DB-015). Nada se elimina; se desactiva.
/// </summary>
[Auditado]
public sealed class Almacen : AuditableEntity
{
    public const string CodigoPrincipal = "A01";
    public const string NombrePrincipal = "Almacén principal";
    public const int CodigoMaxLength = 10;
    public const int NombreMaxLength = 100;

    public Almacen(Guid sucursalId, string codigo, string nombre)
    {
        SucursalId = sucursalId;
        Codigo = codigo;
        Nombre = nombre;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>No cambia después de creado.</summary>
    public Guid SucursalId { get; private set; }

    /// <summary>Mayúsculas, único dentro de la sucursal; <c>A01</c> reservado al principal.</summary>
    public string Codigo { get; private set; }

    public string Nombre { get; private set; }

    public bool EsPrincipal { get; private set; }

    public bool Activo { get; private set; } = true;

    public void Renombrar(string nombre) => Nombre = nombre;

    public void CambiarEstado(bool activo) => Activo = activo;
}
