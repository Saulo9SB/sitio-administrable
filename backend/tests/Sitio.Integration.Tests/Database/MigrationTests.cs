using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sitio.Infrastructure;
using Sitio.Infrastructure.Persistence;
using Sitio.Integration.Tests.Api;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-001: DbContext con Npgsql y snake_case; migraciones aplicables a una BD vacía.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class MigrationTests(PostgreSqlFixture db)
{
    [Fact]
    public async Task Migrations_apply_on_empty_schema_and_create_history_table()
    {
        await using var provider = new ServiceCollection().AddInfrastructure(db.ConnectionString).BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();

        await context.Database.MigrateAsync();

        await using var connection = new NpgsqlConnection(db.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM information_schema.tables WHERE table_schema = @schema AND table_name = '__EFMigrationsHistory'",
            connection);
        command.Parameters.AddWithValue("schema", db.Schema);
        Assert.Equal(1L, (long)(await command.ExecuteScalarAsync())!);

        var applied = await context.Database.GetAppliedMigrationsAsync();
        Assert.Contains(applied, m => m.EndsWith("_Inicial", StringComparison.Ordinal));
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task All_migrations_can_be_reverted_and_applied_again()
    {
        await using var provider = new ServiceCollection().AddInfrastructure(db.ConnectionString).BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        var migrator = context.GetService<IMigrator>();
        await context.Database.MigrateAsync();

        // Revertir todo prueba cada Down (funciones, triggers e índices hechos con SQL directo incluidos).
        await migrator.MigrateAsync(Migration.InitialDatabase);
        Assert.Empty(await context.Database.GetAppliedMigrationsAsync());

        await context.Database.MigrateAsync();
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
    }
}

[Trait("Category", "Api")]
public class MissingConnectionStringTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddInfrastructure_without_connection_string_fails_with_clear_message(string? connectionString)
    {
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(connectionString));

        Assert.Contains("ConnectionStrings:Sitio", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void App_does_not_start_without_connection_string()
    {
        using var factory = AdminApiFactory.With(connectionString: "");

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("ConnectionStrings:Sitio", error.Message, StringComparison.Ordinal);
    }
}
