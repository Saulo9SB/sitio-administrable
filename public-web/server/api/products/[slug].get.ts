import type { H3Event } from 'h3'
import { CACHE_CATALOGO_SEGUNDOS, producto } from '../../utils/catalogo'

const sucursalDe = (event: H3Event) => {
  const s = getQuery(event).sucursal
  return typeof s === 'string' && s ? s.toLowerCase() : null
}

/** GET /api/products/{slug} (PUB-015): ficha con hasta 5 fotos y el disponible de la sucursal. */
export default defineCachedEventHandler(
  (event) => producto(useDb(event), getRouterParam(event, 'slug') ?? '', sucursalDe(event)),
  {
    name: 'catalogo-product',
    maxAge: CACHE_CATALOGO_SEGUNDOS,
    swr: true,
    getKey: (event) => `${getRouterParam(event, 'slug')}:${sucursalDe(event) ?? ''}`,
  },
)
