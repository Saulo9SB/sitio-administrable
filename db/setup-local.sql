-- =====================================================================
-- Preparación del PostgreSQL local de desarrollo (INF-005).
-- Ejecutar UNA vez como SUPERUSUARIO (en EDB Advanced Server: enterprisedb)
-- conectado a la base del proyecto:
--
--   psql -h localhost -p 5444 -U enterprisedb -d shopping_produccion -f db/setup-local.sql
--
-- Es idempotente: se puede volver a ejecutar sin efectos secundarios.
-- =====================================================================

-- 1. Comportamiento de PostgreSQL estándar (igual que Supabase), solo en esta base.
--    El servidor EDB sigue en modo Oracle para las demás bases.
ALTER DATABASE shopping_produccion SET db_dialect = 'postgres';
ALTER DATABASE shopping_produccion SET edb_redwood_date = off;
ALTER DATABASE shopping_produccion SET edb_redwood_strings = off;

-- 2. Extensiones (lista en db/extensions.sql, la misma que usa el CI).
--    En PostgreSQL 11 solo un superusuario puede crearlas.
\ir extensions.sql

-- 3. Permiso para crear roles: la migración de DB-003 crea rol_admin_api,
--    rol_public y rol_cron, igual que se hará en Supabase.
ALTER ROLE shopping_produc CREATEROLE;
