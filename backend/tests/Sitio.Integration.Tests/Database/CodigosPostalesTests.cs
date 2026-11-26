using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sitio.Application.Common;
using Sitio.Infrastructure.Persistence;
using Sitio.Infrastructure.Persistence.Seeds;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-010: catálogo de códigos postales (SEPOMEX), su semilla y la importación del archivo oficial.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class CodigosPostalesTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private sealed class SinFiltro : IFiltroSucursal
    {
        public Guid? SucursalId => null;
    }

    /// <summary>Fragmento con el formato del archivo oficial: leyenda, encabezados y renglones con acentos.</summary>
    private const string Archivo =
        "El Catálogo Nacional de Códigos Postales, es elaborado por Correos de México y se proporciona en forma gratuita.\n" +
        "d_codigo|d_asenta|d_tipo_asenta|D_mnpio|d_estado|d_ciudad|d_CP|c_estado|c_oficina|c_CP|c_tipo_asenta|c_mnpio|id_asenta_cpcons|d_zona|c_cve_ciudad\n" +
        "37000|León de los Aldama Centro|Colonia|León|Guanajuato|León de los Aldama|37001|11|37001||09|020|0001|Urbano|01\n" +
        "37290|Los   Olivos|Fraccionamiento|León|Guanajuato|León de los Aldama|37001|11|37001||21|020|0712|Urbano|01\n" +
        "38000|Celaya Centro|Colonia|Celaya|Guanajuato||38001|11|38001||09|007|0001|Urbano|\n" +
        "3800|CP corto|Colonia|Celaya|Guanajuato||38001|11|38001||09|007|0002|Urbano|\n" +
        "38010||Colonia|Celaya|Guanajuato||38001|11|38001||09|007|0003|Urbano|\n";

    [Fact]
    public Task Lookup_by_postal_code_returns_its_settlements_fast() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync("ANALYZE codigo_postal;");
        var reloj = Stopwatch.StartNew();
        var colonias = await sql.ScalarAsync<long>("SELECT count(*) FROM codigo_postal WHERE cp = '37000' AND municipio = 'León' AND estado = 'Guanajuato'");
        Assert.True(reloj.ElapsedMilliseconds < 50, $"Tardó {reloj.ElapsedMilliseconds} ms");
        Assert.Equal(2L, colonias);
    });

    [Fact]
    public Task Public_role_reads_postal_codes_through_the_view() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync("GRANT rol_public TO CURRENT_USER; SET LOCAL ROLE rol_public;");
        Assert.Equal(2L, await sql.ScalarAsync<long>("SELECT count(*) FROM v_public_codigo_postal WHERE cp = '37000'"));
    });

    [Fact]
    public Task Unknown_postal_code_returns_an_empty_set() => InRollbackAsync(async sql =>
        Assert.Equal(0L, await sql.ScalarAsync<long>("SELECT count(*) FROM codigo_postal WHERE cp = '99999'")));

    [Fact]
    public Task Postal_code_must_have_five_digits() => AssertRejectedByAsync("ck_codigo_postal_formato",
        "INSERT INTO codigo_postal (cp, asentamiento, tipo_asentamiento, municipio, estado) VALUES ('3700A', 'X', 'Colonia', 'León', 'Guanajuato');");

    [Fact]
    public Task Same_settlement_cannot_be_loaded_twice() => AssertRejectedByAsync("ux_codigo_postal_asentamiento",
        "INSERT INTO codigo_postal (cp, asentamiento, tipo_asentamiento, municipio, estado) VALUES ('37000', 'Barrio Arriba', 'Barrio', 'León', 'Guanajuato');");

    [Fact]
    public void Parser_reads_the_official_format_and_discards_bad_rows()
    {
        var (renglones, descartados) = ImportadorSepomex.Parsear(new StringReader(Archivo));
        Assert.Equal(3, renglones.Count);
        Assert.Equal(2, descartados);
        Assert.Equal("Los Olivos", renglones[1].Asentamiento);
        Assert.Null(renglones[2].Ciudad);
    }

    [Fact]
    public void File_without_header_is_rejected() =>
        Assert.Throws<FormatException>(() => ImportadorSepomex.Parsear(new StringReader("37000|Centro|Colonia\n")));

    [Fact]
    public async Task Import_is_idempotent()
    {
        await using var cn = new NpgsqlConnection(Db.ConnectionString);
        await cn.OpenAsync();
        await using var tx = await cn.BeginTransactionAsync();
        var opciones = new DbContextOptionsBuilder<SitioDbContext>().UseNpgsql(cn).UseSnakeCaseNamingConvention().Options;
        await using var ctx = new SitioDbContext(opciones, new SinFiltro());
        await ctx.Database.UseTransactionAsync(tx);

        var (renglones, descartados) = ImportadorSepomex.Parsear(new StringReader(Archivo));
        var primera = await ImportadorSepomex.ImportarAsync(ctx, renglones, descartados);
        // 37000 Centro ya venía en la semilla con la misma ciudad: ni nuevo ni actualizado.
        Assert.Equal(new ImportadorSepomex.Resultado(3, 2, 2, 0), primera);

        var segunda = await ImportadorSepomex.ImportarAsync(ctx, renglones, descartados);
        Assert.Equal(0, segunda.Insertados);
        Assert.Equal(0, segunda.Actualizados);
        Assert.Equal(2, await ctx.CodigosPostales.CountAsync(c => c.Municipio == "Celaya" || c.Cp == "37290"));
        await tx.RollbackAsync();
    }
}
