using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Sitio.Domain.Auditoria;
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
public sealed class SitioDbContext(DbContextOptions<SitioDbContext> options) : IdentityUserContext<Usuario, Guid>(options)
{
    public DbSet<RegimenFiscal> RegimenesFiscales => Set<RegimenFiscal>();

    public DbSet<UsoCfdi> UsosCfdi => Set<UsoCfdi>();

    public DbSet<RegimenFiscalUsoCfdi> RegimenesFiscalesUsosCfdi => Set<RegimenFiscalUsoCfdi>();

    public DbSet<ClaveProdServ> ClavesProdServ => Set<ClaveProdServ>();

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
        builder.ApplyConfigurationsFromAssembly(typeof(SitioDbContext).Assembly);
    }
}
