using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Infrastructure;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-018: unidades de medida, reglas decimales y semilla inicial.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class UnidadMedidaTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    [Fact]
    public Task Decimal_unit_rejects_inconsistent_decimals() => AssertRejectedByAsync(
        "ck_unidad_medida_enteros",
        "INSERT INTO unidad_medida (id,clave,nombre,abreviatura,nombre_plural,clave_unidad_sat,acepta_decimales,decimales,cantidad_minima,incremento,activa,created_at,updated_at,updated_by) " +
        "VALUES (md5('pieza-mal')::uuid,'PZA2','Pieza 2','pz','Piezas','H87',false,2,1,1,true,now(),now(),'prueba');");

    [Fact]
    public Task Decimal_unit_accepts_increment_and_minimum() => AssertAcceptedAsync(
        "INSERT INTO unidad_medida (id,clave,nombre,abreviatura,nombre_plural,clave_unidad_sat,acepta_decimales,decimales,cantidad_minima,incremento,activa,created_at,updated_at,updated_by) " +
        "VALUES (md5('metro-prueba')::uuid,'MTP','Metro prueba','m','Metros','MTR',true,2,0.50,0.50,true,now(),now(),'prueba');");

    [Theory]
    [InlineData("0", "0.5")]
    [InlineData("-1", "1")]
    [InlineData("1", "0")]
    public Task Invalid_quantity_or_increment_is_rejected(string minima, string incremento) => AssertRejectedByAsync(
        "ck_unidad_medida_cantidades",
        $"INSERT INTO unidad_medida (id,clave,nombre,abreviatura,clave_unidad_sat,acepta_decimales,decimales,cantidad_minima,incremento,activa,created_at,updated_at,updated_by) " +
        $"VALUES (md5('{minima}-{incremento}')::uuid,'X{minima}','Unidad {minima}','u','H87',true,2,{minima},{incremento},true,now(),now(),'prueba');");

    [Fact]
    public async Task Seed_contains_expected_units()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        var unidades = await context.UnidadesMedida.AsNoTracking().ToDictionaryAsync(x => x.Clave, x => x);
        Assert.Equal(6, unidades.Count);
        Assert.True(unidades["PZA"].CantidadMinima == 1m);
        Assert.True(unidades["MT"].AceptaDecimales);
        Assert.Equal((short)3, unidades["KG"].Decimales);
    }
}
