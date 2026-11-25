namespace Sitio.Infrastructure.Persistence.Seeds;

/// <summary>
/// Filas iniciales de las tablas de registro único (DB-004, DB-006). Son textos de ejemplo que
/// el administrador reemplaza; el SQL es idempotente (<c>ON CONFLICT DO NOTHING</c>), así que
/// volver a ejecutarlo nunca pisa lo que el administrador ya editó.
/// </summary>
public static class ContentSeed
{
    public const string HomeTitle = "Mi negocio";

    public const string HomeObjective = "Describe aquí a qué se dedica tu negocio y qué ofreces a tus clientes.";

    public const string SiteSettingsSql =
        $"""
        INSERT INTO site_settings (id, title, objective, created_at, updated_at, updated_by)
        VALUES (1, '{HomeTitle}', '{HomeObjective}', now(), now(), 'system')
        ON CONFLICT (id) DO NOTHING;
        """;

    public const string FooterSettingsSql =
        """
        INSERT INTO footer_settings (id, created_at, updated_at, updated_by)
        VALUES (1, now(), now(), 'system')
        ON CONFLICT (id) DO NOTHING;
        """;
}
