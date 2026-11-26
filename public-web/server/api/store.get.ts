import { CACHE_TIENDA_SEGUNDOS, tienda } from '../utils/tienda'

/** GET /api/store (PUB-013): lectura pública cacheada 60 s; solo las columnas del contrato. */
export default defineCachedEventHandler((event) => tienda(useDb(event)), {
  name: 'tienda-store',
  maxAge: CACHE_TIENDA_SEGUNDOS,
  swr: true,
  getKey: () => 'v1',
})
