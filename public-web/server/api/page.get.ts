import { CACHE_SEGUNDOS, obtenerPagina } from '../utils/publico'

/**
 * GET /api/page (PUB-002): Home, secciones y footer en un JSON. Caché SWR de 5 minutos: la segunda
 * llamada sale de la caché, y si la BD cae se sigue sirviendo la última versión buena.
 */
export default defineCachedEventHandler((event) => obtenerPagina(useDb(event)), {
  name: 'pagina-publica',
  maxAge: CACHE_SEGUNDOS,
  swr: true,
  getKey: () => 'v1',
})
