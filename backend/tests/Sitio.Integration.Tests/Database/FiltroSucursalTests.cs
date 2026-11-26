using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sitio.Application.Common;
using Sitio.Infrastructure.Persistence;
using static Sitio.Integration.Tests.Database.DatosPrueba;

namespace Sitio.Integration.Tests.Database;

/// <summary>SEC-009: filtro global por sucursal (datos de QA-001) y vista del aviso de privacidad (PUB-010).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class FiltroSucursalTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private sealed class FiltroFijo(Guid? sucursal) : IFiltroSucursal
    {
        public Guid? SucursalId { get; } = sucursal;
    }

    /// <summary>
    /// Crea los datos de QA-001 en una transacción que siempre se revierte y entrega una fábrica de
    /// contextos de EF Core (con el filtro de la sucursal indicada) sobre esa misma transacción.
    /// </summary>
    private async Task ConDatosAsync(Func<Func<Guid?, Task<SitioDbContext>>, Guid, Guid, Task> prueba)
    {
        await using var cn = new NpgsqlConnection(Db.ConnectionString);
        await cn.OpenAsync();
        await using var tx = await cn.BeginTransactionAsync();
        await using (var cmd = new NpgsqlCommand(Base +
            $"SELECT fn_aplicar_movimiento({Producto(0)}, {A01(Centro)}, 'entrada', 5, NULL, 'qa');" +
            $"SELECT fn_aplicar_movimiento({Producto(0)}, {A01(Norte)}, 'entrada', 7, NULL, 'qa');", cn, tx))
        {
            await cmd.ExecuteNonQueryAsync();
        }

        var contextos = new List<SitioDbContext>();
        async Task<SitioDbContext> Contexto(Guid? sucursal)
        {
            var opciones = new DbContextOptionsBuilder<SitioDbContext>().UseNpgsql(cn).UseSnakeCaseNamingConvention().Options;
            var ctx = new SitioDbContext(opciones, new FiltroFijo(sucursal));
            await ctx.Database.UseTransactionAsync(tx);
            contextos.Add(ctx);
            return ctx;
        }

        var admin = await Contexto(null);
        var centro = await admin.Sucursales.Where(s => s.Abreviatura == "CENTRO").Select(s => s.Id).SingleAsync();
        var norte = await admin.Sucursales.Where(s => s.Abreviatura == "NORTE").Select(s => s.Id).SingleAsync();
        try
        {
            await prueba(Contexto, centro, norte);
        }
        finally
        {
            foreach (var ctx in contextos)
            {
                await ctx.DisposeAsync();
            }

            await tx.RollbackAsync();
        }
    }

    [Fact]
    public Task Branch_user_sees_only_their_branch() => ConDatosAsync(async (contexto, centro, norte) =>
    {
        var ctx = await contexto(centro);

        Assert.All(await ctx.Almacenes.ToListAsync(), a => Assert.Equal(centro, a.SucursalId));
        Assert.All(await ctx.MovimientosInventario.ToListAsync(), m => Assert.Equal(centro, m.SucursalId));
        Assert.Equal([5m], (await ctx.Existencias.ToListAsync()).Select(e => e.Stock));
        Assert.Equal([centro], await ctx.Sucursales.Select(s => s.Id).ToListAsync());
        Assert.Null(await ctx.Sucursales.SingleOrDefaultAsync(s => s.Id == norte));
    });

    [Fact]
    public Task Administrator_sees_every_branch() => ConDatosAsync(async (contexto, _, _) =>
    {
        var ctx = await contexto(null);
        var stocks = await ctx.Existencias.Where(e => e.Stock > 0).Select(e => e.Stock).ToListAsync();
        Assert.Contains(5m, stocks);
        Assert.Contains(7m, stocks);
    });

    [Fact]
    public Task Privacy_view_only_exists_with_text_and_public_role_reads_it() => InRollbackAsync(async sql =>
    {
        Assert.Equal(0L, await sql.ScalarAsync<long>("SELECT count(*) FROM v_public_aviso_privacidad"));
        await sql.ExecAsync("UPDATE footer_settings SET privacy_notice = 'Tus datos se usan solo para tu pedido.';" +
            "GRANT rol_public TO CURRENT_USER; SET LOCAL ROLE rol_public;");
        Assert.Equal("Tus datos se usan solo para tu pedido.", await sql.ScalarAsync<string>("SELECT texto FROM v_public_aviso_privacidad"));
    });
}
