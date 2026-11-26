import { leerEntrada, validarCarrito } from '../../utils/carrito'

/** POST /api/cart/validate (PUB-023): precios y disponibles actuales del carrito, con lo que cambió. Sin caché. */
export default defineEventHandler(async (event) => {
  const entrada = leerEntrada(await readBody(event).catch(() => null))
  return validarCarrito(useDb(event), entrada)
})
