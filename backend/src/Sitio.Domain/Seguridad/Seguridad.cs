using Sitio.Domain.Common;

namespace Sitio.Domain.Seguridad;

/// <summary>
/// Permisos del sistema (doc 04 §11.4, D-28, D-44): lista fija en el código, uno por acción
/// (<c>módulo.acción</c>). Los roles se arman marcando permisos. El admin-web usa las mismas claves.
/// </summary>
public static class Permisos
{
    public const string ContenidoVer = "contenido.ver";
    public const string ContenidoEditar = "contenido.editar";
    public const string PedidosVer = "pedidos.ver";
    public const string PedidosGestionar = "pedidos.gestionar";
    public const string PedidosMarcarPagado = "pedidos.marcar_pagado";
    public const string ProductosVer = "productos.ver";
    public const string ProductosEditar = "productos.editar";
    public const string InventarioVer = "inventario.ver";
    public const string InventarioAjustar = "inventario.ajustar";
    public const string ClientesVer = "clientes.ver";
    public const string ClientesEditar = "clientes.editar";
    public const string ConfiguracionVer = "configuracion.ver";
    public const string ConfiguracionEditar = "configuracion.editar";
    public const string UsuariosVer = "usuarios.ver";
    public const string UsuariosEditar = "usuarios.editar";
    public const string AuditoriaVer = "auditoria.ver";

    public static readonly IReadOnlyList<(string Clave, string Descripcion)> Todos =
    [
        (ContenidoVer, "Ver el contenido del sitio"),
        (ContenidoEditar, "Editar Home, secciones y footer"),
        (PedidosVer, "Ver pedidos"),
        (PedidosGestionar, "Crear pedidos y cambiar su estado de entrega"),
        (PedidosMarcarPagado, "Registrar pagos manuales"),
        (ProductosVer, "Ver productos y catálogos"),
        (ProductosEditar, "Crear y editar productos, categorías y marcas"),
        (InventarioVer, "Ver existencias"),
        (InventarioAjustar, "Registrar entradas y ajustes de inventario"),
        (ClientesVer, "Ver clientes"),
        (ClientesEditar, "Crear y editar clientes"),
        (ConfiguracionVer, "Ver la configuración de la tienda"),
        (ConfiguracionEditar, "Cambiar tienda, tema y métodos de pago"),
        (UsuariosVer, "Ver usuarios y roles"),
        (UsuariosEditar, "Crear usuarios y roles"),
        (AuditoriaVer, "Consultar la bitácora de auditoría"),
    ];
}

/// <summary>
/// Rol del admin (D-28). El Administrador viene de fábrica (<see cref="EsSistema"/>): ve todo, sin
/// sucursal y sin necesitar permisos marcados. Los demás roles los arma el Administrador.
/// </summary>
[Auditado]
public sealed class Rol : AuditableEntity
{
    public const int NombreMaxLength = 60;
    public const string Administrador = "Administrador";

    public Rol(string nombre)
    {
        Nombre = nombre;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public string Nombre { get; private set; }

    /// <summary>Solo el Administrador. No se borra, no cambia esta marca y no necesita sucursal.</summary>
    public bool EsSistema { get; private set; }

    public bool Activo { get; private set; } = true;

    public void Renombrar(string nombre) => Nombre = nombre;
}

/// <summary>Permiso marcado en un rol.</summary>
public sealed class RolPermiso
{
    public RolPermiso(Guid rolId, string permiso)
    {
        RolId = rolId;
        Permiso = permiso;
    }

    public Guid RolId { get; private set; }

    public string Permiso { get; private set; }
}

/// <summary>Catálogo de permisos en la BD (para la FK de <see cref="RolPermiso"/>); lo llena la semilla.</summary>
public sealed class Permiso
{
    public const int ClaveMaxLength = 60;
    public const int DescripcionMaxLength = 200;

    public Permiso(string clave, string descripcion)
    {
        Clave = clave;
        Descripcion = descripcion;
    }

    public string Clave { get; private set; }

    public string Descripcion { get; private set; }
}
