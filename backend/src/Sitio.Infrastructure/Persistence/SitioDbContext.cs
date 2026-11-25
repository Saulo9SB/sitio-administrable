using Microsoft.EntityFrameworkCore;
using Sitio.Domain.Sat;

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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SitioDbContext).Assembly);
    }
}
