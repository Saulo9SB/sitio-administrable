import { CACHE_CATALOGO_SEGUNDOS, parametrosCatalogo, productos } from '../utils/catalogo'

/** GET /api/products (PUB-014): búsqueda y filtros del catálogo; 24 por página; caché 30 s por consulta. */
export default defineCachedEventHandler(
  (event) => productos(useDb(event), parametrosCatalogo(getQuery(event))),
  {
    name: 'catalogo-products',
    maxAge: CACHE_CATALOGO_SEGUNDOS,
    swr: true,
    getKey: (event) => JSON.stringify(parametrosCatalogo(getQuery(event))),
  },
)
