-- Usuarios LOGIN de las aplicaciones para el stack Docker local (DB-003).
-- Se ejecuta DESPUÉS de las migraciones de EF Core: los roles de grupo
-- (rol_admin_api, rol_public, rol_cron) los crea la migración RolesBd.
--
--   docker compose --profile setup run --rm db-roles
--
-- Variables (se pasan con psql -v, nunca en el repositorio):
--   admin_password, public_password
\set ON_ERROR_STOP on

DO $validacion$
BEGIN
    IF :'admin_password' = '' OR :'public_password' = '' THEN
        RAISE EXCEPTION 'Faltan contraseñas: pasa -v admin_password=... -v public_password=...';
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'rol_admin_api')
       OR NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'rol_public') THEN
        RAISE EXCEPTION 'Faltan los roles de grupo: aplica primero las migraciones EF Core';
    END IF;
END
$validacion$;

DO $roles$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'sitio_admin_api') THEN
        EXECUTE format('CREATE ROLE sitio_admin_api LOGIN PASSWORD %L', :'admin_password');
    ELSE
        EXECUTE format('ALTER ROLE sitio_admin_api LOGIN PASSWORD %L', :'admin_password');
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'sitio_public') THEN
        EXECUTE format('CREATE ROLE sitio_public LOGIN PASSWORD %L', :'public_password');
    ELSE
        EXECUTE format('ALTER ROLE sitio_public LOGIN PASSWORD %L', :'public_password');
    END IF;
END
$roles$;

GRANT rol_admin_api TO sitio_admin_api;
GRANT rol_public TO sitio_public;
