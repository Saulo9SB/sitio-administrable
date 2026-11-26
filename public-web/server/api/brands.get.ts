import { CACHE_TIENDA_SEGUNDOS, marcas } from '../utils/tienda'

/** GET /api/brands (PUB-013): lectura pública cacheada 60 s; solo las columnas del contrato. */
export default defineCachedEventHandler((event) => marcas(useDb(event)), {
  name: 'tienda-brands',
  maxAge: CACHE_TIENDA_SEGUNDOS,
  swr: true,
  getKey: () => 'v1',
})
