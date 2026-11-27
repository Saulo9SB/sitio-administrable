import { CACHE_SAT_SEGUNDOS, catalogosFiscales } from '../../utils/sat'

/** GET /api/sat/fiscal (PUB-028): regímenes fiscales (con sus usos de CFDI) y usos de CFDI. */
export default defineCachedEventHandler((event) => catalogosFiscales(useDb(event)), {
  name: 'sat-fiscal',
  maxAge: CACHE_SAT_SEGUNDOS,
  swr: true,
})
