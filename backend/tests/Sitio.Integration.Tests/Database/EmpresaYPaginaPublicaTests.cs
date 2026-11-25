using System.Text.Json;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-012 (empresa) y DB-007 (vista pública de la página).</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class EmpresaYPaginaPublicaTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private const string SaDeCv = "md5('regimen_capital:' || 'S.A. de C.V.')::uuid";

    private static string Empresa(
        string tipo = "moral", string rfc = "FTO150312AB1", string regimen = "601", string uso = "G03",
        string capital = SaDeCv, string abreviatura = "FERRLEON", string razon = "FERRETERIA EL TORNILLO", string cp = "37000") =>
        "INSERT INTO empresa (id, abreviatura, razon_social, tipo_persona, rfc, regimen_fiscal, regimen_capital_id, uso_cfdi, codigo_postal_fiscal, activa, created_at, updated_at, updated_by) " +
        $"VALUES (md5(random()::text || clock_timestamp()::text)::uuid, '{abreviatura}', '{razon}', '{tipo}', '{rfc}', '{regimen}', {capital}, '{uso}', '{cp}', true, now(), now(), 'prueba');";

    // ---- DB-012 ----

    [Fact]
    public Task Valid_legal_entity_is_accepted() => AssertAcceptedAsync(Empresa());

    [Fact]
    public Task Valid_individual_is_accepted() =>
        AssertAcceptedAsync(Empresa(tipo: "fisica", rfc: "PEGJ800101AB1", regimen: "612", capital: "NULL", abreviatura: "JPEREZ", razon: "JUAN PEREZ GOMEZ"));

    [Fact]
    public Task Individual_with_capital_regime_is_rejected() => AssertRejectedByAsync(
        "ck_empresa_capital_solo_moral", Empresa(tipo: "fisica", rfc: "PEGJ800101AB1", regimen: "612"));

    [Theory]
    [InlineData("moral", "PEGJ800101AB1")]   // 13 para moral
    [InlineData("fisica", "FTO150312AB1")]   // 12 para física
    public Task Rfc_length_must_match_person_type(string tipo, string rfc) =>
        AssertRejectedByAsync("ck_empresa_rfc", Empresa(tipo: tipo, rfc: rfc, regimen: tipo == "moral" ? "601" : "612", capital: "NULL"));

    [Theory]
    [InlineData("fto150312ab1")]   // minúsculas
    [InlineData("FTO15031AAB1")]   // fecha con letra
    public Task Malformed_rfc_is_rejected(string rfc) => AssertRejectedByAsync("ck_empresa_rfc_formato", Empresa(rfc: rfc));

    [Fact]
    public Task Duplicate_rfc_is_rejected() =>
        AssertRejectedByAsync("ix_empresa_rfc", Empresa() + Empresa(abreviatura: "OTRA"));

    [Fact]
    public Task Duplicate_abbreviation_is_rejected() =>
        AssertRejectedByAsync("ix_empresa_abreviatura", Empresa() + Empresa(rfc: "OTR150312AB1"));

    [Theory]
    [InlineData("ferrleon")]
    [InlineData("FERR-LEON")]
    public Task Abbreviation_must_be_uppercase_letters_and_digits(string abreviatura) =>
        AssertRejectedByAsync("ck_empresa_abreviatura", Empresa(abreviatura: abreviatura));

    [Fact]
    public Task Lowercase_legal_name_is_rejected() =>
        AssertRejectedByAsync("ck_empresa_razon_social", Empresa(razon: "Ferreteria El Tornillo"));

    [Fact]
    public Task Postal_code_must_have_five_digits() => AssertRejectedByAsync("ck_empresa_codigo_postal", Empresa(cp: "3700A"));

    [Fact]
    public Task Regime_for_individuals_is_rejected_for_legal_entity() =>
        AssertRejectedByAsync("ck_empresa_regimen_tipo_persona", Empresa(regimen: "612"));

    [Fact]
    public Task Use_only_for_individuals_is_rejected_for_legal_entity() =>
        AssertRejectedByAsync("ck_empresa_uso_tipo_persona", Empresa(uso: "D01"));

    [Fact]
    public Task Unknown_sat_regime_is_rejected() =>
        AssertRejectedByAsync("ck_empresa_regimen_tipo_persona", Empresa(regimen: "999"));

    // ---- DB-007 ----

    private static async Task<JsonElement> PaginaAsync(Sql sql) =>
        JsonDocument.Parse(await sql.ScalarAsync<string>("SELECT page::text FROM v_public_page")).RootElement;

    [Fact]
    public Task Page_has_home_sections_and_footer() => InRollbackAsync(async sql =>
    {
        var page = await PaginaAsync(sql);
        Assert.Equal("Mi negocio", page.GetProperty("home").GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Array, page.GetProperty("sections").ValueKind);
        Assert.Equal(JsonValueKind.Array, page.GetProperty("footer").GetProperty("socialLinks").ValueKind);
        Assert.False(page.GetProperty("footer").GetProperty("hasPrivacyNotice").GetBoolean());
        Assert.True(page.TryGetProperty("updatedAt", out _));
    });

    [Fact]
    public Task Only_visible_sections_and_links_appear_in_order() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync(
            "INSERT INTO section (id, title, layout, is_visible, sort_order, created_at, updated_at, updated_by) VALUES " +
            "(md5('s1')::uuid, 'Segunda', 'grid', true, 2, now(), now(), 'prueba')," +
            "(md5('s2')::uuid, 'Primera', 'carousel', true, 1, now(), now(), 'prueba')," +
            "(md5('s3')::uuid, 'Oculta', 'grid', false, 3, now(), now(), 'prueba');" +
            "INSERT INTO section_image (id, section_id, image_key, alt_text, sort_order, width, height, created_at, updated_at, updated_by) VALUES " +
            "(md5('i2')::uuid, md5('s2')::uuid, 'home/b.webp', 'Segunda imagen', 2, 800, 600, now(), now(), 'prueba')," +
            "(md5('i1')::uuid, md5('s2')::uuid, 'home/a.webp', 'Primera imagen', 1, 800, 600, now(), now(), 'prueba');" +
            "INSERT INTO social_link (id, network, url, sort_order, is_visible, created_at, updated_at, updated_by) VALUES " +
            "(md5('l1')::uuid, 'instagram', 'https://instagram.com/negocio', 1, true, now(), now(), 'prueba')," +
            "(md5('l2')::uuid, 'facebook', 'https://facebook.com/negocio', 2, false, now(), now(), 'prueba');");

        var page = await PaginaAsync(sql);
        var sections = page.GetProperty("sections").EnumerateArray().ToList();

        Assert.Equal(["Primera", "Segunda"], sections.Select(s => s.GetProperty("title").GetString()));
        Assert.Equal(["home/a.webp", "home/b.webp"],
            sections[0].GetProperty("images").EnumerateArray().Select(i => i.GetProperty("key").GetString()));
        Assert.Equal(["instagram"],
            page.GetProperty("footer").GetProperty("socialLinks").EnumerateArray().Select(l => l.GetProperty("network").GetString()));
    });

    [Fact]
    public Task Public_role_reads_the_page_view() => InRollbackAsync(async sql =>
    {
        await sql.ExecAsync("GRANT rol_public TO CURRENT_USER; SET LOCAL ROLE rol_public;");
        Assert.Equal(1L, await sql.ScalarAsync<long>("SELECT count(*) FROM v_public_page"));
    });

    [Fact]
    public Task Public_role_cannot_read_sections_directly() =>
        AssertRejectedAsync("42501", "GRANT rol_public TO CURRENT_USER; SET LOCAL ROLE rol_public; SELECT 1 FROM section;");
}
