using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sitio.Application.Common;
using Sitio.Domain.Common;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-002: el interceptor llena created_at, updated_at y updated_by contra PostgreSQL real.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class AuditingTests(PostgreSqlFixture db) : IAsyncLifetime
{
    private static readonly DateTime T0 = new(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);

    public async Task InitializeAsync()
    {
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            CREATE TABLE IF NOT EXISTS prueba_auditoria (
                id serial PRIMARY KEY,
                texto text NOT NULL,
                created_at timestamptz NOT NULL,
                updated_at timestamptz NOT NULL,
                updated_by varchar(100) NOT NULL)
            """, connection);
        await command.ExecuteNonQueryAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Insert_fills_dates_in_utc_and_current_user()
    {
        var clock = new FixedClock(T0);
        await using var context = CreateContext(new FixedUser("ana"), clock);
        var nota = new NotaPrueba { Texto = "alta" };

        context.Notas.Add(nota);
        await context.SaveChangesAsync();

        var guardada = await ReloadAsync(nota.Id);
        Assert.Equal(T0, guardada.CreatedAt);
        Assert.Equal(T0, guardada.UpdatedAt);
        Assert.Equal(DateTimeKind.Utc, guardada.CreatedAt.Kind);
        Assert.Equal("ana", guardada.UpdatedBy);
    }

    [Fact]
    public async Task Update_changes_updated_fields_but_never_created_at()
    {
        var clock = new FixedClock(T0);
        var user = new FixedUser("ana");
        await using var context = CreateContext(user, clock);
        var nota = new NotaPrueba { Texto = "alta" };
        context.Notas.Add(nota);
        await context.SaveChangesAsync();

        clock.Now = T0.AddHours(2);
        user.Name = "luis";
        nota.Texto = "cambio";
        // Aunque el código intente tocar created_at, el interceptor lo protege.
        context.Entry(nota).Property(n => n.CreatedAt).CurrentValue = T0.AddYears(-1);
        await context.SaveChangesAsync();

        var guardada = await ReloadAsync(nota.Id);
        Assert.Equal(T0, guardada.CreatedAt);
        Assert.Equal(T0.AddHours(2), guardada.UpdatedAt);
        Assert.Equal("luis", guardada.UpdatedBy);
    }

    [Fact]
    public async Task Without_authenticated_user_updated_by_is_system_never_null()
    {
        await using var context = CreateContext(new SystemCurrentUser(), new FixedClock(T0));
        var nota = new NotaPrueba { Texto = "proceso nocturno" };

        context.Notas.Add(nota);
        await context.SaveChangesAsync();

        var guardada = await ReloadAsync(nota.Id);
        Assert.Equal(AuditableEntity.SystemUser, guardada.UpdatedBy);
    }

    private PruebaAuditoriaContext CreateContext(ICurrentUser user, TimeProvider clock) => new(
        new DbContextOptionsBuilder<PruebaAuditoriaContext>()
            .UseNpgsql(db.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(new AuditingInterceptor(user, clock))
            .Options);

    private async Task<NotaPrueba> ReloadAsync(int id)
    {
        await using var fresh = CreateContext(new SystemCurrentUser(), TimeProvider.System);
        return await fresh.Notas.AsNoTracking().SingleAsync(n => n.Id == id);
    }

    private sealed class FixedClock(DateTime now) : TimeProvider
    {
        public DateTime Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private sealed class FixedUser(string name) : ICurrentUser
    {
        public string Name { get; set; } = name;

        public string? UserName => Name;
    }
}

public sealed class NotaPrueba : AuditableEntity
{
    public int Id { get; set; }

    public string Texto { get; set; } = string.Empty;
}

public sealed class PruebaAuditoriaContext(DbContextOptions<PruebaAuditoriaContext> options) : DbContext(options)
{
    public DbSet<NotaPrueba> Notas => Set<NotaPrueba>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<NotaPrueba>().ToTable("prueba_auditoria").ConfigureAuditColumns();
    }
}
