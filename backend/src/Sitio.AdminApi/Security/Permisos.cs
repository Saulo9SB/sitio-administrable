using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Sitio.Domain.Seguridad;

namespace Sitio.AdminApi.Security;

/// <summary>
/// SEC-007: qué permiso pide cada ruta de <c>/api/admin</c>. GET usa el de lectura; POST, PUT, PATCH y
/// DELETE, el de escritura. Una tabla central (en vez de anotar endpoint por endpoint) hace que la
/// matriz se lea de un vistazo, que DOC-003 la documente y que una prueba verifique que ningún
/// endpoint quedó sin regla.
/// </summary>
public static class PermisosPorRuta
{
    public const string PrefijoPolitica = "permiso:";

    /// <summary>Rutas que solo piden sesión (sin permiso): la sesión misma y lo que cualquier usuario necesita.</summary>
    public static readonly IReadOnlyList<(string Metodo, string Ruta)> SoloSesion =
    [
        ("*", "/api/admin/auth/"),
        ("GET", "/api/admin/tema"),          // el admin lo necesita para pintarse (API-068)
        ("POST", "/api/admin/imagenes/validar"),
        // API-008: catálogos SAT y de códigos postales, de solo lectura y públicos por naturaleza;
        // los usan productos, clientes, empresa y zonas, así que basta la sesión.
        ("GET", "/api/admin/catalogos/sat/"),
        ("GET", "/api/admin/catalogos/cp/"),
    ];

    /// <summary>Prefijo de ruta → (permiso de lectura, permiso de escritura). Gana el prefijo más largo.</summary>
    public static readonly IReadOnlyList<(string Prefijo, string Lectura, string Escritura)> Reglas =
    [
        ("/api/admin/home", Permisos.ContenidoVer, Permisos.ContenidoEditar),
        ("/api/admin/footer", Permisos.ContenidoVer, Permisos.ContenidoEditar),
        ("/api/admin/sections", Permisos.ContenidoVer, Permisos.ContenidoEditar),
        ("/api/admin/section-images", Permisos.ContenidoVer, Permisos.ContenidoEditar), // API-024
        ("/api/admin/tema", Permisos.ConfiguracionVer, Permisos.ConfiguracionEditar),
        ("/api/admin/store-settings", Permisos.ConfiguracionVer, Permisos.ConfiguracionEditar),
        ("/api/admin/payment-methods", Permisos.ConfiguracionVer, Permisos.ConfiguracionEditar),
        ("/api/admin/empresas", Permisos.ConfiguracionVer, Permisos.ConfiguracionEditar),
        ("/api/admin/sucursales", Permisos.ConfiguracionVer, Permisos.ConfiguracionEditar),
        ("/api/admin/almacenes", Permisos.ConfiguracionVer, Permisos.ConfiguracionEditar),
        ("/api/admin/catalogos/regimen-capital", Permisos.ConfiguracionVer, Permisos.ConfiguracionEditar),
        ("/api/admin/products", Permisos.ProductosVer, Permisos.ProductosEditar),
        ("/api/admin/marcas", Permisos.ProductosVer, Permisos.ProductosEditar),
        ("/api/admin/categories", Permisos.ProductosVer, Permisos.ProductosEditar),
        ("/api/admin/unidades-medida", Permisos.ProductosVer, Permisos.ProductosEditar),
        ("/api/admin/audit", Permisos.AuditoriaVer, Permisos.AuditoriaVer),
        ("/api/admin/users", Permisos.UsuariosVer, Permisos.UsuariosEditar),
        ("/api/admin/inventory", Permisos.InventarioVer, Permisos.InventarioAjustar),
        ("/api/admin/customers", Permisos.ClientesVer, Permisos.ClientesEditar),
        ("/api/admin/contacts", Permisos.ClientesVer, Permisos.ClientesEditar),
        ("/api/admin/sale-types", Permisos.ConfiguracionVer, Permisos.ConfiguracionEditar),
        ("/api/admin/delivery-zones", Permisos.ConfiguracionVer, Permisos.ConfiguracionEditar),
        ("/api/admin/roles", Permisos.UsuariosVer, Permisos.UsuariosEditar),
        ("/api/admin/permisos", Permisos.UsuariosVer, Permisos.UsuariosEditar),
        // API-050: pedidos. Registrar pagos manuales y entregar-y-cobrar piden pedidos.marcar_pagado (API-053/055),
        // igual que reembolsar y atender un pago tardío (API-057/058): mueven dinero.
        ("/api/admin/orders", Permisos.PedidosVer, Permisos.PedidosGestionar),
        ("/api/admin/orders/{id:guid}/payments", Permisos.PedidosVer, Permisos.PedidosMarcarPagado),
        ("/api/admin/orders/{id:guid}/deliver-and-pay", Permisos.PedidosVer, Permisos.PedidosMarcarPagado),
        ("/api/admin/orders/{id:guid}/refund", Permisos.PedidosVer, Permisos.PedidosMarcarPagado),
        ("/api/admin/orders/{id:guid}/late-payment", Permisos.PedidosVer, Permisos.PedidosMarcarPagado),
    ];

    /// <summary>¿La ruta solo pide sesión?</summary>
    public static bool EsSoloSesion(string metodo, string ruta) =>
        SoloSesion.Any(s => (s.Metodo == "*" || s.Metodo == metodo)
            && (s.Ruta.EndsWith('/') ? ruta.StartsWith(s.Ruta, StringComparison.Ordinal) : ruta == s.Ruta));

    /// <summary>Permiso para un método y una ruta, o <c>null</c> si no hay regla.</summary>
    public static string? PermisoPara(string metodo, string ruta)
    {
        var regla = Reglas
            .Where(r => ruta == r.Prefijo || ruta.StartsWith(r.Prefijo + "/", StringComparison.Ordinal))
            .OrderByDescending(r => r.Prefijo.Length)
            .Select(r => ((string, string)?)(r.Lectura, r.Escritura))
            .FirstOrDefault();
        return regla is { } r2 ? (metodo == HttpMethods.Get ? r2.Item1 : r2.Item2) : null;
    }

    /// <summary>
    /// Convención del grupo: a cada endpoint le agrega la política <c>permiso:&lt;clave&gt;</c> según
    /// la tabla. Corre al final (<c>Finally</c>), cuando el endpoint ya tiene su ruta y su método.
    /// </summary>
    public static RouteGroupBuilder ConPermisosPorRuta(this RouteGroupBuilder grupo)
    {
        ArgumentNullException.ThrowIfNull(grupo);
        ((IEndpointConventionBuilder)grupo).Finally(b =>
        {
            if (b is not RouteEndpointBuilder ruta)
            {
                return;
            }

            var patron = "/" + (ruta.RoutePattern.RawText ?? "").TrimStart('/');
            foreach (var metodo in b.Metadata.OfType<IHttpMethodMetadata>().SelectMany(m => m.HttpMethods).Distinct().ToList())
            {
                if (EsSoloSesion(metodo, patron))
                {
                    continue;
                }

                if (PermisoPara(metodo, patron) is { } permiso)
                {
                    b.Metadata.Add(new AuthorizeAttribute { Policy = PrefijoPolitica + permiso });
                }
            }
        });
        return grupo;
    }
}

/// <summary>Crea al vuelo la política <c>permiso:x</c> = sesión + claim <c>permiso</c> = x.</summary>
public sealed class ProveedorPoliticasPermiso(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        ArgumentNullException.ThrowIfNull(policyName);
        if (policyName.StartsWith(PermisosPorRuta.PrefijoPolitica, StringComparison.Ordinal))
        {
            return new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim(ClaimsSitio.Permiso, policyName[PermisosPorRuta.PrefijoPolitica.Length..])
                .Build();
        }

        return await base.GetPolicyAsync(policyName).ConfigureAwait(false);
    }
}
