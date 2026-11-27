import { createError, getRequestHeader, getRequestIP, readBody, setResponseStatus } from 'h3'
import { crearPedido, leerPedido } from '../../utils/orden'
import { verificarTurnstile } from '../../utils/turnstile'

/**
 * POST /api/orders (PUB-030): forma del cuerpo → Turnstile → fn_crear_pedido. Sin caché.
 * 400 cuerpo inválido · 403 Turnstile inválido · 409 regla de negocio (código en data.code) · 503 BD.
 */
export default defineEventHandler(async (event) => {
  const pedido = leerPedido(await readBody(event).catch(() => null))
  const { turnstileSecretKey } = useRuntimeConfig(event)
  // En Cloudflare la IP real del cliente llega en cf-connecting-ip.
  const ip = getRequestHeader(event, 'cf-connecting-ip') ?? getRequestIP(event) ?? null
  if (!(await verificarTurnstile(pedido.turnstile, ip, { secreto: turnstileSecretKey }))) {
    throw createError({ statusCode: 403, statusMessage: 'Verificación fallida', data: { code: 'turnstile_invalido' } })
  }
  const creado = await crearPedido(useDb(event), pedido)
  setResponseStatus(event, 201)
  return creado
})
