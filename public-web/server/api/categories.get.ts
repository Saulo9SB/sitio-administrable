import { CACHE_TIENDA_SEGUNDOS, categorias } from '../utils/tienda'

/** GET /api/categories (PUB-013): lectura pública cacheada 60 s; solo las columnas del contrato. */
export default defineCachedEventHandler((event) => categorias(useDb(event)), {
  name: 'tienda-categories',
  maxAge: CACHE_TIENDA_SEGUNDOS,
  swr: true,
  getKey: () => 'v1',
})
