import postgres from 'postgres'
import type { H3Event } from 'h3'

/**
 * Conexión a PostgreSQL del sitio público (PUB-001), con el usuario del rol `rol_public` (DB-003):
 * solo lee vistas públicas y ejecuta las funciones que se le conceden.
 *
 * - La cadena va en `runtimeConfig.databaseUrl` (privado, `NUXT_DATABASE_URL`): nunca llega al
 *   navegador. `npm run verificar-bundle` lo comprueba sobre el build.
 * - `prepare: false`: el pooler de Supabase en modo transacción no admite sentencias preparadas.
 * - Una conexión por petición: en Cloudflare Workers un socket no se comparte entre peticiones.
 *   Se cierra al terminar la respuesta (plugin `server/plugins/db.ts`).
 */
export type Sql = ReturnType<typeof postgres>

export function crearSql(url: string): Sql {
  return postgres(url, {
    prepare: false,
    max: 1,
    idle_timeout: 5,
    connect_timeout: 10,
    connection: { application_name: 'public-web' },
  })
}

export function useDb(event: H3Event): Sql {
  const existente = event.context.db as Sql | undefined
  if (existente) return existente

  const { databaseUrl } = useRuntimeConfig(event)
  if (!databaseUrl) {
    throw createError({ statusCode: 503, statusMessage: 'Base de datos no configurada' })
  }
  const sql = crearSql(databaseUrl)
  event.context.db = sql
  return sql
}
