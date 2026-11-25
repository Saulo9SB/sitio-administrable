using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sitio.Infrastructure;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>
/// Base de las pruebas de esquema: aplica las migraciones en el esquema temporal y ofrece
/// ayudas para probar restricciones con SQL directo. Cada prueba corre dentro de una transacción
/// que se revierte, así las filas de una prueba no afectan a otra (p. ej. un orden único).
/// </summary>
public abstract class SchemaTestBase(PostgreSqlFixture db) : IAsyncLifetime
{
    private ServiceProvider? provider;

    protected PostgreSqlFixture Db { get; } = db;

    public async Task InitializeAsync()
    {
        provider = new ServiceCollection().AddInfrastructure(Db.ConnectionString).BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SitioDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (provider is not null)
        {
            await provider.DisposeAsync();
        }
    }

    /// <summary>Ámbito con un <see cref="SitioDbContext"/> e interceptor de auditoría, como los registra la API.</summary>
    protected AsyncServiceScope CreateScope() => provider!.CreateAsyncScope();

    /// <summary>Ejecuta <paramref name="body"/> en una transacción que siempre se revierte.</summary>
    protected async Task InRollbackAsync(Func<Sql, Task> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        await using var connection = new NpgsqlConnection(Db.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await body(new Sql(connection, transaction));
        await transaction.RollbackAsync();
    }

    /// <summary>
    /// Ejecuta <paramref name="sql"/> en su propia transacción revertida y devuelve el error de PostgreSQL.
    /// Falla si el SQL no viola nada. <c>SET CONSTRAINTS ALL IMMEDIATE</c> fuerza también las restricciones diferidas.
    /// </summary>
    protected async Task<PostgresException> ViolationAsync(string sql)
    {
        PostgresException? error = null;
        await InRollbackAsync(async s =>
        {
            error = await Assert.ThrowsAsync<PostgresException>(async () =>
            {
                await s.ExecAsync(sql);
                await s.ExecAsync("SET CONSTRAINTS ALL IMMEDIATE");
            });
        });
        return error!;
    }

    /// <summary>Comprueba que <paramref name="sql"/> es rechazado por la restricción <paramref name="constraint"/>.</summary>
    protected async Task AssertRejectedByAsync(string constraint, string sql)
    {
        var error = await ViolationAsync(sql);
        Assert.Equal(constraint, error.ConstraintName);
    }

    /// <summary>Comprueba que <paramref name="sql"/> es rechazado con el código de error <paramref name="sqlState"/>.</summary>
    protected async Task AssertRejectedAsync(string sqlState, string sql)
    {
        var error = await ViolationAsync(sql);
        Assert.Equal(sqlState, error.SqlState);
    }

    /// <summary>Comprueba que <paramref name="sql"/> se acepta (dentro de una transacción revertida).</summary>
    protected Task AssertAcceptedAsync(string sql) => InRollbackAsync(async s =>
    {
        await s.ExecAsync(sql);
        await s.ExecAsync("SET CONSTRAINTS ALL IMMEDIATE");
    });

    /// <summary>Conexión y transacción de una prueba.</summary>
    protected sealed class Sql(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        public async Task<int> ExecAsync(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            return await command.ExecuteNonQueryAsync();
        }

        public async Task<T> ScalarAsync<T>(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            return (T)(await command.ExecuteScalarAsync())!;
        }
    }
}
