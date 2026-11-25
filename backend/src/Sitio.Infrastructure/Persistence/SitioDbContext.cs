using Microsoft.EntityFrameworkCore;
using Sitio.Domain.Content;
using Sitio.Domain.Productos;
using Sitio.Domain.Sat;
using Sitio.Domain.Tema;

namespace Sitio.Infrastructure.Persistence;

/// <summary>
/// Contexto de EF Core de la API de administración. Las entidades se agregan
/// en las tareas DB-xxx, cada una con su configuración en <c>Persistence/Configurations</c>.
/// </summary>
public sealed class SitioDbContext(DbContextOptions<SitioDbContext> options) : DbContext(options)
{
    public DbSet<RegimenFiscal> RegimenesFiscales => Set<RegimenFiscal>();

    public DbSet<UsoCfdi> UsosCfdi => Set<UsoCfdi>();

    public DbSet<RegimenFiscalUsoCfdi> RegimenesFiscalesUsosCfdi => Set<RegimenFiscalUsoCfdi>();

    public DbSet<SiteSettings> SiteSettings => Set<SiteSettings>();

    public DbSet<Section> Sections => Set<Section>();

    public DbSet<SectionImage> SectionImages => Set<SectionImage>();

    public DbSet<FooterSettings> FooterSettings => Set<FooterSettings>();

    public DbSet<SocialLink> SocialLinks => Set<SocialLink>();

    public DbSet<PaletaTema> PaletasTema => Set<PaletaTema>();

    public DbSet<TemaConfiguracion> TemaConfiguracion => Set<TemaConfiguracion>();

    public DbSet<Marca> Marcas => Set<Marca>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SitioDbContext).Assembly);
    }
}
