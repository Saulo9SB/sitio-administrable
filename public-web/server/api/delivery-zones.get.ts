import { getQuery } from 'h3'
import { CACHE_TIENDA_SEGUNDOS, zonasEntrega } from '../utils/tienda'

/** GET /api/delivery-zones?sucursal= (PUB-013): zonas de una sucursal activa; inactiva o desconocida → 404. */
export default defineCachedEventHandler(
  (event) => zonasEntrega(useDb(event), getQuery(event).sucursal as string | undefined),
  {
    name: 'tienda-zonas',
    maxAge: CACHE_TIENDA_SEGUNDOS,
    swr: true,
    getKey: (event) => String(getQuery(event).sucursal ?? ''),
  },
)
