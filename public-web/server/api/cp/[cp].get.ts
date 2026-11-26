import { CACHE_CP_SEGUNDOS, codigoPostal } from '../../utils/cp'

/** GET /api/cp/{cp} (PUB-034): colonias, municipio y estado. Caché de un día por CP. */
export default defineCachedEventHandler((event) => codigoPostal(useDb(event), getRouterParam(event, 'cp')), {
  name: 'catalogo-cp',
  maxAge: CACHE_CP_SEGUNDOS,
  swr: true,
  getKey: (event) => getRouterParam(event, 'cp') ?? '',
})
