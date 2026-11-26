using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Sitio.AdminApi.Errors;

/// <summary>
/// Traduce una violación de restricción de PostgreSQL a 409 con un <c>code</c> estable. La BD es la
/// autoridad (índices únicos, triggers con nombre de restricción): aunque dos peticiones pasen la
/// validación al mismo tiempo, la segunda recibe un error claro y no un 500.
/// </summary>
public static class DbConstraintErrors
{
    /// <summary>Restricciones con un código y un mensaje propios. Las demás usan el genérico de su tipo.</summary>
    private static readonly Dictionary<string, (string Code, string Message)> Conocidas = new(StringComparer.Ordinal)
    {
        ["ux_marca_nombre_activa"] = ("marca_duplicada", "Ya existe una marca activa con ese nombre."),
        ["ix_marca_slug"] = ("marca_slug_duplicado", "Ya existe una marca con ese slug."),
        ["ux_regimen_capital_abreviatura"] = ("regimen_capital_duplicado", "Ya existe un régimen capital con esa abreviatura."),
        ["ix_unidad_medida_clave"] = ("unidad_duplicada", "Ya existe una unidad con esa clave."),
        ["ix_unidad_medida_nombre"] = ("unidad_duplicada", "Ya existe una unidad con ese nombre."),
        ["fk_unidad_medida_sat_clave_unidad_clave_unidad_sat"] = ("clave_sat_inexistente", "La clave de unidad SAT no existe."),
        ["ix_empresa_rfc"] = ("rfc_duplicado", "Ya existe una empresa con ese RFC."),
        ["ix_empresa_abreviatura"] = ("empresa_duplicada", "Ya existe una empresa con esa abreviatura."),
        ["ix_sucursal_empresa_id_abreviatura"] = ("sucursal_duplicada", "Ya existe una sucursal con esa abreviatura en la empresa."),
        ["ux_sucursal_empresa_nombre"] = ("sucursal_duplicada", "Ya existe una sucursal con ese nombre en la empresa."),
        ["ux_social_link_network"] = ("red_duplicada", "Esa red social ya está en el footer; solo \"otra\" se puede repetir."),
        ["ux_categoria_nombre_activa"] = ("categoria_duplicada", "Ya existe una categoría activa con ese nombre."),
        ["ix_categoria_slug"] = ("categoria_slug_duplicado", "Ya existe una categoría con ese slug."),
        ["ix_almacen_sucursal_id_codigo"] = ("almacen_duplicado", "Ya existe un almacén con ese código en la sucursal."),
        ["ux_rol_nombre"] = ("rol_duplicado", "Ya existe un rol con ese nombre."),
        ["ux_zona_entrega_nombre"] = ("zona_duplicada", "Ya existe una zona con ese nombre en la sucursal."),
        ["ux_zona_entrega_cp"] = ("zona_cp_duplicado", "Un código postal (o colonia) está repetido en la zona."),
        ["ux_cliente_telefono"] = ("telefono_duplicado", "Ese teléfono ya es de otro cliente."),
        ["ux_telefono_cliente"] = ("telefono_duplicado", "Ese teléfono ya es de otro cliente."),
        ["ux_contacto_telefono"] = ("telefono_duplicado", "Ese teléfono ya es de otro contacto."),
        ["ux_cliente_rfc"] = ("rfc_duplicado", "Ya existe un cliente con ese RFC."),
        ["ck_producto_publicado_categoria"] = ("producto_sin_categoria_activa", "Un producto publicado necesita una categoría principal activa."),
        ["ck_producto_publicable"] = ("producto_incompleto", "Un producto publicado no puede quedarse sin un dato obligatorio."),
        ["ux_producto_nombre_activo"] = ("nombre_duplicado", "Ya existe un producto con ese nombre."),
        ["ix_producto_codigo_barras"] = ("codigo_barras_duplicado", "Ese código de barras ya es de otro producto."),
        ["ix_producto_slug"] = ("producto_slug_duplicado", "Ya existe un producto con ese slug."),
        ["ck_producto_imagen_maximo"] = ("limite_imagenes", "Un producto puede tener como máximo 5 imágenes."),
        ["ck_section_image_maximo"] = ("limite_imagenes", "Una sección admite como máximo 30 imágenes."),
    };

    /// <summary>Devuelve el ProblemDetails si la excepción es una violación de restricción; si no, <c>null</c>.</summary>
    public static ProblemDetails? From(DbUpdateException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (exception.InnerException is not PostgresException pg)
        {
            return null;
        }

        (string Code, string Message)? error = pg.ConstraintName is { } name && Conocidas.TryGetValue(name, out var conocida)
            ? conocida
            : pg.SqlState switch
            {
                PostgresErrorCodes.UniqueViolation => ("registro_duplicado", "Ya existe un registro con esos datos."),
                PostgresErrorCodes.ForeignKeyViolation => ("referencia_invalida", "El registro relacionado no existe o está en uso."),
                PostgresErrorCodes.CheckViolation => ("regla_de_datos", "Los datos no cumplen una regla del sistema."),
                PostgresErrorCodes.RestrictViolation => ("operacion_no_permitida", "La operación no está permitida."),
                _ => null,
            };

        return error is null
            ? null
            : new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "La operación no se puede completar.",
                Detail = error.Value.Message,
                Extensions = { ["code"] = error.Value.Code },
            };
    }
}
