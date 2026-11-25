using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sitio.Infrastructure;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-019: categorías y datos SAT sugeridos.</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class CategoriaTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    [Fact]
    public async Task Seed_loads_menu_categories()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        var menu = await context.Categorias.AsNoTracking().Where(x => x.MostrarEnMenu).OrderBy(x => x.Orden).ToListAsync();
        Assert.Equal(["Herramientas", "Tornillería", "Cables"], menu.Select(x => x.Nombre));
    }

    /// <summary>Alta de categoría para las pruebas (también la usan las de producto_categoria).</summary>
    internal static string SqlCategoria(string nombre, string slug, bool activa = true, bool menu = false) =>
        "INSERT INTO categoria (id,nombre,slug,orden,activa,mostrar_en_menu,created_at,updated_at,updated_by) " +
        $"VALUES (md5('categoria:' || '{slug}')::uuid,'{nombre}','{slug}',1,{(activa ? "true" : "false")},{(menu ? "true" : "false")},now(),now(),'prueba');";

    [Fact]
    public Task Duplicate_normalized_name_is_rejected() => AssertRejectedByAsync(
        "ux_categoria_nombre_activa", SqlCategoria("Regalos", "regalos-a") + SqlCategoria("REGALÓS", "regalos-b"));

    [Fact]
    public Task Inactive_category_releases_its_name() =>
        AssertAcceptedAsync(SqlCategoria("Regalos", "regalos-viejo", activa: false) + SqlCategoria("Regalos", "regalos"));

    [Fact]
    public Task Inactive_category_in_menu_is_rejected() => AssertRejectedByAsync(
        "ck_categoria_menu_activa", SqlCategoria("Temporada", "temporada", activa: false, menu: true));

    [Fact]
    public Task Invalid_slug_is_rejected() => AssertRejectedByAsync(
        "ck_categoria_slug",
        "INSERT INTO categoria (id,nombre,slug,orden,activa,mostrar_en_menu,created_at,updated_at,updated_by) " +
        "VALUES (md5('cat-slug')::uuid,'Categoría','Mala categoria',1,true,false,now(),now(),'prueba');");

    [Fact]
    public Task Invalid_sat_values_are_rejected() => AssertRejectedByAsync(
        "ck_categoria_iva",
        "INSERT INTO categoria (id,nombre,slug,orden,activa,mostrar_en_menu,objeto_impuesto_sugerido,tasa_iva_sugerida,created_at,updated_at,updated_by) " +
        "VALUES (md5('cat-iva')::uuid,'IVA inválido','iva-invalido',1,true,false,'02',0.10,now(),now(),'prueba');");

    [Fact]
    public Task Unknown_sat_key_is_rejected_by_fk() => AssertRejectedByAsync(
        "fk_categoria_sat_clave_prod_serv_clave_prod_serv_sugerida",
        "INSERT INTO categoria (id,nombre,slug,orden,activa,mostrar_en_menu,clave_prod_serv_sugerida,created_at,updated_at,updated_by) " +
        "VALUES (md5('cat-fk')::uuid,'Sin clave SAT','sin-clave',1,true,false,'99999999',now(),now(),'prueba');");
}
