namespace Sitio.Infrastructure.Persistence;

/// <summary>
/// Roles de PostgreSQL con privilegios mínimos (DB-003, RNF-05). Son roles de grupo
/// (<c>NOLOGIN</c>): no tienen contraseña ni se conectan. Cada aplicación se conecta con su propio
/// usuario con LOGIN, miembro de uno de ellos, que se crea fuera de las migraciones (ver
/// backend/README.md), así ninguna contraseña queda en el repositorio.
/// </summary>
/// <remarks>
/// Los roles son del servidor y no de la base, así que se crean solo si no existen y el Down no los
/// borra (pueden tener privilegios en otras bases o esquemas). Los privilegios sí son del esquema
/// actual (<c>current_schema()</c>), que en las pruebas es el esquema temporal de cada corrida.
/// </remarks>
public static class SqlRoles
{
    public const string AdminApi = "rol_admin_api";
    public const string Public = "rol_public";
    public const string Cron = "rol_cron";

    /// <summary>Tablas que la API de admin solo lee: catálogos del SAT que cargan las migraciones.</summary>
    private const string TablasSoloLectura = "tablename LIKE 'sat\\_%'";

    public const string Create =
        $$"""
        DO $$
        DECLARE
            v_rol text;
        BEGIN
            FOREACH v_rol IN ARRAY ARRAY['{{AdminApi}}', '{{Public}}', '{{Cron}}'] LOOP
                IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_rol) THEN
                    EXECUTE format('CREATE ROLE %I NOLOGIN', v_rol);
                END IF;
            END LOOP;
        END;
        $$;

        DO $$
        DECLARE
            s text := current_schema();
            v_rol text;
            v_tabla text;
        BEGIN
            -- Nadie más que los roles de la app usa el esquema. En Supabase, anon y authenticated
            -- (los roles de PostgREST) tampoco: el sitio no expone la BD por la API de Supabase.
            EXECUTE format('REVOKE ALL ON SCHEMA %I FROM PUBLIC', s);
            FOREACH v_rol IN ARRAY ARRAY['anon', 'authenticated'] LOOP
                IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_rol) THEN
                    EXECUTE format('REVOKE ALL ON SCHEMA %I FROM %I', s, v_rol);
                    EXECUTE format('REVOKE ALL ON ALL TABLES IN SCHEMA %I FROM %I', s, v_rol);
                    EXECUTE format('REVOKE ALL ON ALL SEQUENCES IN SCHEMA %I FROM %I', s, v_rol);
                    EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I REVOKE ALL ON TABLES FROM %I', s, v_rol);
                    EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I REVOKE ALL ON SEQUENCES FROM %I', s, v_rol);
                END IF;
            END LOOP;

            EXECUTE format('GRANT USAGE ON SCHEMA %I TO {{AdminApi}}, {{Public}}, {{Cron}}', s);

            -- API de admin: CRUD en las tablas de la app, hoy y las que creen migraciones futuras.
            EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA %I TO {{AdminApi}}', s);
            EXECUTE format('GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA %I TO {{AdminApi}}', s);
            EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO {{AdminApi}}', s);
            EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I GRANT USAGE, SELECT ON SEQUENCES TO {{AdminApi}}', s);

            -- Excepciones: catálogos SAT de solo lectura, historial de migraciones sin acceso,
            -- bitácora sin cambios ni borrado, registros únicos y métodos de pago sin borrado.
            FOR v_tabla IN SELECT tablename FROM pg_tables WHERE schemaname = s AND {{TablasSoloLectura}} LOOP
                EXECUTE format('REVOKE INSERT, UPDATE, DELETE ON %I.%I FROM {{AdminApi}}', s, v_tabla);
            END LOOP;
            EXECUTE format('REVOKE ALL ON %I.%I FROM {{AdminApi}}', s, '__EFMigrationsHistory');
            EXECUTE format('REVOKE UPDATE, DELETE ON %I.audit_log FROM {{AdminApi}}', s);
            FOREACH v_tabla IN ARRAY ARRAY['site_settings', 'footer_settings', 'tema_configuracion', 'store_settings', 'metodo_pago'] LOOP
                EXECUTE format('REVOKE DELETE ON %I.%I FROM {{AdminApi}}', s, v_tabla);
            END LOOP;

            -- rol_public y rol_cron no tienen privilegios sobre tablas: el sitio público lee vistas
            -- (DB-034, DB-048) y ejecuta funciones (DB-044) que se le conceden una por una.
        END;
        $$;
        """;

    public const string Drop =
        $$"""
        DO $$
        DECLARE
            s text := current_schema();
        BEGIN
            EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I REVOKE ALL ON TABLES FROM {{AdminApi}}', s);
            EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I REVOKE ALL ON SEQUENCES FROM {{AdminApi}}', s);
            EXECUTE format('REVOKE ALL ON ALL TABLES IN SCHEMA %I FROM {{AdminApi}}, {{Public}}, {{Cron}}', s);
            EXECUTE format('REVOKE ALL ON ALL SEQUENCES IN SCHEMA %I FROM {{AdminApi}}, {{Public}}, {{Cron}}', s);
            EXECUTE format('REVOKE ALL ON SCHEMA %I FROM {{AdminApi}}, {{Public}}, {{Cron}}', s);
        END;
        $$;
        """;

    /// <summary>DB-048: tema efectivo para el sitio público. Solo rol_public la lee (y la API de admin, sin escribir).</summary>
    public const string CreateVistaPublicaTema =
        $$"""
        CREATE VIEW v_public_tema AS
        SELECT p.clave AS paleta_clave,
               coalesce(c.color_marca, p.color_marca) AS color_marca,
               coalesce(c.color_acento, p.color_acento) AS color_acento,
               c.logo_clave,
               c.logo_alt,
               greatest(c.updated_at, p.updated_at) AS updated_at
          FROM tema_configuracion c
          JOIN paleta_tema p ON p.id = c.paleta_id;

        REVOKE ALL ON v_public_tema FROM {{AdminApi}};
        GRANT SELECT ON v_public_tema TO {{AdminApi}}, {{Public}};
        """;

    public const string DropVistaPublicaTema = "DROP VIEW v_public_tema;";
}
