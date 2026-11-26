import { createError } from 'h3'
import { CACHE_SEGUNDOS } from '../utils/publico'

/**
 * GET /api/aviso-privacidad (PUB-010): el texto del aviso desde `v_public_aviso_privacidad`.
 * Sin texto capturado → 404 (la página tampoco existe y el footer no la enlaza).
 */
export default defineCachedEventHandler(
  async (event) => {
    const filas = await useDb(event)<{ texto: string }[]>`SELECT texto FROM v_public_aviso_privacidad`
    if (!filas[0]) {
      throw createError({ statusCode: 404, statusMessage: 'Sin aviso de privacidad' })
    }
    return { texto: filas[0].texto }
  },
  { name: 'aviso-privacidad', maxAge: CACHE_SEGUNDOS, swr: true, getKey: () => 'v1' },
)
