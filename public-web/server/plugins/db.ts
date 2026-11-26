import type { Sql } from '../utils/db'

/** Cierra la conexión de la petición al terminar (PUB-001): en Workers no se reutiliza entre peticiones. */
export default defineNitroPlugin((nitro) => {
  nitro.hooks.hook('afterResponse', async (event) => {
    const sql = event.context.db as Sql | undefined
    if (sql) {
      event.context.db = undefined
      await sql.end({ timeout: 2 })
    }
  })
})
