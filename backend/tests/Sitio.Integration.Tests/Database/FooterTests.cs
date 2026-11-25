using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sitio.Domain.Content;
using Sitio.Infrastructure.Persistence;

namespace Sitio.Integration.Tests.Database;

/// <summary>DB-006: footer de registro único y redes sociales (una por red, salvo "otra").</summary>
[Trait("Category", "Integration")]
[Collection(PostgreSqlCollection.Name)]
public class FooterTests(PostgreSqlFixture db) : SchemaTestBase(db)
{
    private static string Red(string network, int order, string url = "https://ejemplo.com/negocio", string label = "NULL", string visible = "true") =>
        "INSERT INTO social_link (id, network, label, url, sort_order, is_visible, created_at, updated_at, updated_by) " +
        $"VALUES (md5(random()::text || clock_timestamp()::text)::uuid, '{network}', {label}, '{url}', {order}, {visible}, now(), now(), 'prueba');";

    [Fact]
    public async Task Migration_creates_one_empty_footer_row()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();

        var footer = Assert.Single(await context.FooterSettings.AsNoTracking().ToListAsync());

        Assert.Equal(1, footer.Id);
        Assert.Null(footer.Phone);
        Assert.Null(footer.PrivacyNotice);
    }

    [Fact]
    public Task Second_footer_row_is_rejected() => AssertRejectedByAsync(
        "ck_footer_settings_singleton",
        "INSERT INTO footer_settings (id, created_at, updated_at, updated_by) VALUES (2, now(), now(), 'x')");

    [Fact]
    public Task Deleting_the_footer_is_rejected() =>
        AssertRejectedAsync(PostgresErrorCodes.RestrictViolation, "DELETE FROM footer_settings");

    [Theory]
    [InlineData("ck_footer_settings_phone", "phone = '477123456'")]                 // 9 dígitos
    [InlineData("ck_footer_settings_phone", "phone = '477-123-45'")]                // con guiones: se guarda solo dígitos
    [InlineData("ck_footer_settings_email", "email = 'ventas@negocio'")]
    [InlineData("ck_footer_settings_email", "email = 'ventas @negocio.mx'")]
    [InlineData("ck_footer_settings_maps_url", "maps_url = 'http://maps.google.com/x'")]
    [InlineData("ck_footer_settings_whatsapp_number", "whatsapp_number = '4771234567'")]   // sin código de país
    [InlineData("ck_footer_settings_whatsapp_number", "whatsapp_number = '+524771234567'")]
    [InlineData("ck_footer_settings_whatsapp_mensaje_con_numero", "whatsapp_message = 'Hola'")]
    [InlineData("ck_footer_settings_tagline", "tagline = ''")]                       // vacío se guarda NULL
    [InlineData("ck_footer_settings_logo_con_alt", "logo_image_key = 'footer/logo.webp'")]
    public Task Invalid_footer_values_are_rejected(string constraint, string set) =>
        AssertRejectedByAsync(constraint, $"UPDATE footer_settings SET {set} WHERE id = 1");

    [Fact]
    public Task Complete_valid_footer_is_accepted() => AssertAcceptedAsync(
        """
        UPDATE footer_settings SET
            logo_image_key = 'footer/logo.webp', logo_alt = 'Logo de Florería Luna',
            tagline = repeat('f', 160), phone = '4771234567', email = 'ventas@floreria-luna.mx',
            address = repeat('d', 200), maps_url = 'https://maps.app.goo.gl/abc',
            whatsapp_number = '524771234567', whatsapp_message = repeat('m', 200),
            business_hours = 'Lun–Vie 9:00–18:00 · Sáb 10:00–14:00', copyright_name = 'Florería Luna',
            privacy_notice = repeat('a', 50000)
        WHERE id = 1
        """);

    [Fact]
    public Task Privacy_notice_over_limit_is_rejected() => AssertRejectedByAsync(
        "ck_footer_settings_privacy_notice", "UPDATE footer_settings SET privacy_notice = repeat('a', 50001) WHERE id = 1");

    [Fact]
    public Task Two_instagram_links_are_rejected() =>
        AssertRejectedByAsync("ux_social_link_network", Red("instagram", 1) + Red("instagram", 2));

    [Fact]
    public Task Two_otra_links_are_allowed() =>
        AssertAcceptedAsync(Red("otra", 1, label: "'Pinterest'") + Red("otra", 2, label: "'Threads'"));

    [Fact]
    public Task Otra_without_label_is_rejected() =>
        AssertRejectedByAsync("ck_social_link_label", Red("otra", 1));

    [Fact]
    public Task Label_on_a_known_network_is_rejected() =>
        AssertRejectedByAsync("ck_social_link_label", Red("facebook", 1, label: "'Mi Facebook'"));

    [Theory]
    [InlineData("myspace", "https://myspace.com/x", "ck_social_link_network")]
    [InlineData("facebook", "http://facebook.com/x", "ck_social_link_url")]
    [InlineData("facebook", "https://", "ck_social_link_url")]
    public Task Invalid_links_are_rejected(string network, string url, string constraint) =>
        AssertRejectedByAsync(constraint, Red(network, 1, url));

    [Fact]
    public Task Duplicate_link_order_is_rejected_at_commit() =>
        AssertRejectedByAsync("uq_social_link_sort_order", Red("facebook", 1) + Red("instagram", 1));

    [Fact]
    public async Task Ef_core_saves_hidden_link_as_hidden_and_maps_network()
    {
        await using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SitioDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var link = new SocialLink(SocialNetwork.TikTok, "https://www.tiktok.com/@floreria", 1);
        context.Entry(link).Property(l => l.IsVisible).CurrentValue = false;
        context.SocialLinks.Add(link);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var leida = await context.SocialLinks.SingleAsync(l => l.Id == link.Id);
        var enBd = await context.Database
            .SqlQuery<string>($"SELECT network AS \"Value\" FROM social_link WHERE id = {link.Id}")
            .SingleAsync();

        Assert.False(leida.IsVisible);
        Assert.Equal(SocialNetwork.TikTok, leida.Network);
        Assert.Equal("tiktok", enBd);
        await transaction.RollbackAsync();
    }
}
