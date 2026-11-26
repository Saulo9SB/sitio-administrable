import { consultarPedido } from '../../utils/pedido'

/**
 * GET /api/orders/{token} (PUB-032): seguimiento del pedido. Sin caché: el estado cambia y el
 * enlace es privado del comprador; tampoco se indexa.
 */
export default defineEventHandler((event) => {
  setResponseHeaders(event, { 'Cache-Control': 'private, no-store', 'X-Robots-Tag': 'noindex, nofollow' })
  return consultarPedido(useDb(event), getRouterParam(event, 'token'))
})
