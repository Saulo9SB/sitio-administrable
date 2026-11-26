import { CACHE_TIENDA_SEGUNDOS, sucursales } from '../utils/tienda'

/** GET /api/branches (PUB-013): lectura pública cacheada 60 s; solo las columnas del contrato. */
export default defineCachedEventHandler((event) => sucursales(useDb(event)), {
  name: 'tienda-branches',
  maxAge: CACHE_TIENDA_SEGUNDOS,
  swr: true,
  getKey: () => 'v1',
})
