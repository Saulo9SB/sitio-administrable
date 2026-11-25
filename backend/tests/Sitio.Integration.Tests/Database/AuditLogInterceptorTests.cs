using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Domain.Auditoria;
using Sitio.Domain.Common;
using Sitio.Domain.Productos;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>API-002: bitácora automática de entidades [Auditado].</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class AuditLogInterceptorTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private sealed class ConSecreto
    {
        public string Nombre { get; set; } = "";

        [NoAuditar]
        public string HashContrasena { get; set; } = "";
    }

    [Fact]
    public void Properties_marked_NoAuditar_are_sensitive()
    {
        Assert.True(AuditoriaJson.EsSensible(typeof(ConSecreto).GetProperty(nameof(ConSecreto.HashContrasena))));
        Assert.False(AuditoriaJson.EsSensible(typeof(ConSecreto).GetProperty(nameof(ConSecreto.Nombre))));
    }

    [Fact]
    public async Task Create_and_deactivate_are_logged_in_the_same_save_without_audit_columns()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();

        var marca = new Marca("Bitácora", "bitacora", 1);
        context.Marcas.Add(marca);
        await context.SaveChangesAsync();
        marca.CambiarEstado(false);
        await context.SaveChangesAsync();

        var renglones = await context.AuditLog.AsNoTracking()
            .Where(a => a.Entidad == "marca" && a.EntidadId == marca.Id.ToString())
            .OrderBy(a => a.Id).ToListAsync();

        Assert.Equal([AccionAuditoria.Alta, AccionAuditoria.Desactivacion], renglones.Select(r => r.Accion));
        Assert.Contains("\"nombre\"", renglones[0].Despues, StringComparison.Ordinal);
        Assert.DoesNotContain("updated_at", renglones[0].Despues, StringComparison.Ordinal);
        Assert.Equal("{\"activa\": true}", renglones[1].Antes);
        Assert.Equal("system", renglones[1].Usuario);
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task Entities_not_marked_are_not_logged()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var antes = await context.AuditLog.CountAsync();

        context.Add(new Sitio.Domain.Content.Section(40, Sitio.Domain.Content.SectionLayout.Grid));
        await context.SaveChangesAsync();

        Assert.Equal(antes, await context.AuditLog.CountAsync());
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task Saving_without_real_changes_writes_nothing()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var antes = await context.AuditLog.CountAsync();

        var home = await context.SiteSettings.SingleAsync();
        home.Actualizar(home.Title, home.Objective);
        await context.SaveChangesAsync();

        Assert.Equal(antes, await context.AuditLog.CountAsync());
        await transaction.RollbackAsync();
    }
}
