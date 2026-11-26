import { CACHE_SEGUNDOS, cssDelTema, leerColoresTema } from '../utils/publico'

/**
 * GET /tema.css (PUB-037): variables de la marca del negocio, generadas con @sitio/tema a partir de
 * los dos colores guardados en el admin. Siempre responde 200 con CSS: si la BD no responde, con la
 * paleta Base. Se enlaza con <link rel="stylesheet">, así la CSP no necesita estilos en línea.
 */
export default defineCachedEventHandler(
  async (event) => {
    setHeader(event, 'Content-Type', 'text/css; charset=utf-8')
    const colores = useRuntimeConfig(event).databaseUrl ? await leerColoresTema(useDb(event)) : undefined
    return cssDelTema(colores)
  },
  { name: 'tema-css', maxAge: CACHE_SEGUNDOS, swr: true, getKey: () => 'v1' },
)
