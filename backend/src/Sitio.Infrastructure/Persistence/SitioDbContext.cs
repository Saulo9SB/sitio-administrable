using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Sitio.Application.Common;
using Sitio.Domain.Auditoria;
using Sitio.Domain.Clientes;
using Sitio.Domain.Content;
using Sitio.Domain.Empresas;
using Sitio.Domain.Productos;
using Sitio.Domain.Sat;
using Sitio.Domain.Seguridad;
using Sitio.Domain.Tema;
using Sitio.Domain.Tienda;
using Sitio.Infrastructure.Identity;
using Sitio.Infrastructure.Persistence.Configurations;

namespace Sitio.Infrastructure.Persistence;

/// <summary>
/// Contexto de EF Core de la API de administración. Las entidades se agregan
/// en las tareas DB-xxx, cada una con su configuración en <c>Persistence/Configurations</c>.
/// Hereda de <c>IdentityUserContext</c> (DB-016): usuarios de ASP.NET Identity sin sus tablas de
/// roles, porque cada usuario tiene un solo rol con permisos (doc 04 §11.4).
/// </summary>
public sealed class SitioDbContext(DbContextOptions<SitioDbContext> options, IFiltroSucursal filtroSucursal)
    : IdentityUserContext<Usuario, Guid>(options)
{
    /// <summary>
    /// SEC-009: sucursal del usuario actual (null = sin filtro). EF Core la lee en cada consulta como
    /// parámetro, así que el mismo modelo sirve para todos los usuarios.
    /// </summary>
    public Guid? SucursalFiltro => filtroSucursal.SucursalId;

    public DbSet<RegimenFiscal> RegimenesFiscales => Set<RegimenFiscal>();

    public DbSet<UsoCfdi> UsosCfdi => Set<UsoCfdi>();

    public DbSet<RegimenFiscalUsoCfdi> RegimenesFiscalesUsosCfdi => Set<RegimenFiscalUsoCfdi>();

    public DbSet<ClaveProdServ> ClavesProdServ => Set<ClaveProdServ>();

    public DbSet<CodigoPostal> CodigosPostales => Set<CodigoPostal>();

    public DbSet<ZonaEntrega> ZonasEntrega => Set<ZonaEntrega>();

    public DbSet<ZonaEntregaCp> ZonasEntregaCp => Set<ZonaEntregaCp>();

    public DbSet<TipoVenta> TiposVenta => Set<TipoVenta>();

    public DbSet<Pedido> Pedidos => Set<Pedido>();

    public DbSet<LineaPedido> LineasPedido => Set<LineaPedido>();

    public DbSet<LineaSuministro> LineasSuministro => Set<LineaSuministro>();

    public DbSet<Pago> Pagos => Set<Pago>();

    public DbSet<Reembolso> Reembolsos => Set<Reembolso>();

    public DbSet<HistorialPedido> HistorialPedidos => Set<HistorialPedido>();

    /// <summary>
    /// <c>normalizar_nombre(texto)</c> de la BD: sin acentos, minúsculas y espacios simples. Solo se
    /// usa dentro de consultas LINQ (búsquedas sin acentos).
    /// </summary>
    [DbFunction("normalizar_nombre")]
    public static string NormalizarNombre(string texto) => throw new NotSupportedException("Solo dentro de consultas LINQ.");

    public DbSet<Cliente> Clientes => Set<Cliente>();

    public DbSet<ClienteContacto> ClientesContactos => Set<ClienteContacto>();

    public DbSet<ClaveUnidad> ClavesUnidad => Set<ClaveUnidad>();

    public DbSet<SiteSettings> SiteSettings => Set<SiteSettings>();

    public DbSet<Section> Sections => Set<Section>();

    public DbSet<SectionImage> SectionImages => Set<SectionImage>();

    public DbSet<FooterSettings> FooterSettings => Set<FooterSettings>();

    public DbSet<SocialLink> SocialLinks => Set<SocialLink>();

    public DbSet<PaletaTema> PaletasTema => Set<PaletaTema>();

    public DbSet<TemaConfiguracion> TemaConfiguracion => Set<TemaConfiguracion>();

    public DbSet<Marca> Marcas => Set<Marca>();

    public DbSet<UnidadMedida> UnidadesMedida => Set<UnidadMedida>();

    public DbSet<Categoria> Categorias => Set<Categoria>();

    public DbSet<Producto> Productos => Set<Producto>();

    public DbSet<ProductoImagen> ProductoImagenes => Set<ProductoImagen>();

    public DbSet<ProductoCategoria> ProductoCategorias => Set<ProductoCategoria>();

    public DbSet<ProductoMarca> ProductoMarcas => Set<ProductoMarca>();

    public DbSet<RegimenCapital> RegimenesCapital => Set<RegimenCapital>();

    public DbSet<Empresa> Empresas => Set<Empresa>();

    public DbSet<Sucursal> Sucursales => Set<Sucursal>();

    public DbSet<Almacen> Almacenes => Set<Almacen>();

    public DbSet<StoreSettings> StoreSettings => Set<StoreSettings>();

    public DbSet<MetodoPago> MetodosPago => Set<MetodoPago>();

    public DbSet<AuditLog> AuditLog => Set<AuditLog>();

    public DbSet<Existencia> Existencias => Set<Existencia>();

    public DbSet<MovimientoInventario> MovimientosInventario => Set<MovimientoInventario>();

    public DbSet<Rol> Roles => Set<Rol>();

    public DbSet<Permiso> Permisos => Set<Permiso>();

    public DbSet<RolPermiso> RolPermisos => Set<RolPermiso>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.OnModelCreating(builder);
        IdentityTablas.Renombrar(builder);

        // SEC-009: un usuario que no es Administrador solo ve su sucursal, sus almacenes, sus
        // existencias y sus movimientos, aunque el endpoint olvide filtrar. Saltarse el filtro
        // (IgnoreQueryFilters) solo se permite en código marcado "SEC-009: revisado" (lo verifica una prueba).
        builder.Entity<Sucursal>().HasQueryFilter(s => SucursalFiltro == null || s.Id == SucursalFiltro);
        builder.Entity<Almacen>().HasQueryFilter(a => SucursalFiltro == null || a.SucursalId == SucursalFiltro);
        builder.Entity<MovimientoInventario>().HasQueryFilter(m => SucursalFiltro == null || m.SucursalId == SucursalFiltro);
        builder.Entity<Pedido>().HasQueryFilter(p => SucursalFiltro == null || p.SucursalId == SucursalFiltro);

        // DB-029: folio consecutivo de los pedidos ("F-000123").
        builder.HasSequence<long>(PedidoConfiguration.FolioSecuencia);
        builder.Entity<Existencia>().HasQueryFilter(e =>
            SucursalFiltro == null || Set<Almacen>().Any(a => a.Id == e.AlmacenId && a.SucursalId == SucursalFiltro));
        builder.ApplyConfigurationsFromAssembly(typeof(SitioDbContext).Assembly);
    }
}
