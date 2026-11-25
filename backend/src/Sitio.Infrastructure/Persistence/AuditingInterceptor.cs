using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Sitio.Application.Common;
using Sitio.Domain.Common;
using Sitio.Infrastructure.Identity;

namespace Sitio.Infrastructure.Persistence;

/// <summary>
/// Llena created_at, updated_at y updated_by de toda <see cref="AuditableEntity"/> al guardar (DB-002).
/// Además impide que una modificación cambie created_at.
/// </summary>
public sealed class AuditingInterceptor(ICurrentUser currentUser, TimeProvider clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Apply(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Apply(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var user = AuditableEntity.NormalizeUser(currentUser.UserName);

        foreach (var entry in context.ChangeTracker.Entries<AuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.MarkCreated(now, user);
                    break;

                case EntityState.Modified:
                    entry.Entity.MarkUpdated(now, user);
                    entry.Property(e => e.CreatedAt).IsModified = false;
                    break;
            }
        }

        // Usuario hereda de IdentityUser (no de AuditableEntity), pero lleva las mismas columnas.
        foreach (var entry in context.ChangeTracker.Entries<Usuario>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
            }

            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedBy = user;
                if (entry.State == EntityState.Modified)
                {
                    entry.Property(e => e.CreatedAt).IsModified = false;
                }
            }
        }
    }
}
