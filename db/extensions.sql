-- Extensiones que necesita el proyecto. Fuente única: la usan db/setup-local.sql
-- (PostgreSQL local) y el CI (.github/workflows/backend.yml, PostgreSQL 17).
-- Requiere superusuario. Idempotente.
--
--   unaccent: búsquedas sin acentos y nombres únicos normalizados.
--   pg_trgm:  búsqueda por similitud (claves SAT, productos).
--   pgcrypto: gen_random_bytes para el token de seguimiento de pedidos.
CREATE EXTENSION IF NOT EXISTS unaccent;
CREATE EXTENSION IF NOT EXISTS pg_trgm;
CREATE EXTENSION IF NOT EXISTS pgcrypto;
