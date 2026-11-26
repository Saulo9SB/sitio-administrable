import { createError } from 'h3'
import { esHexValido, generarTema, PALETA_BASE, temaACss } from '@sitio/tema'
import type { Sql } from './db'

/** Mismo tiempo de caché que el resto del sitio público: un cambio del admin se ve en ≤ 5 minutos. */
export const CACHE_SEGUNDOS = 300

/**
 * PUB-002: la página (Home, secciones y footer) desde la vista `v_public_page` (DB-007).
 * Si la BD falla responde 503 con un cuerpo controlado (sin detalles internos); la ruta cacheada
 * sigue sirviendo la última versión buena mientras tanto.
 */
export async function obtenerPagina(sql: Sql): Promise<unknown> {
  let filas: { page: unknown }[]
  try {
    filas = await sql<{ page: unknown }[]>`SELECT page FROM v_public_page`
  } catch {
    throw createError({
      statusCode: 503,
      statusMessage: 'Servicio no disponible',
      data: { code: 'bd_no_disponible', detail: 'No pudimos cargar el sitio. Intenta de nuevo en unos minutos.' },
    })
  }

  if (!filas[0]) {
    throw createError({ statusCode: 503, statusMessage: 'Servicio no disponible', data: { code: 'pagina_sin_datos' } })
  }
  return filas[0].page
}

export interface ColoresPublicos {
  color_marca: string
  color_acento: string
}

/**
 * PUB-037: hoja con las variables de la marca. Usa `html:root` (más específico que el `:root` de
 * tema-base.css) para ganar sin depender del orden de carga. Solo interpola colores validados
 * como hex aquí y en la BD; si faltan o no son válidos, usa la paleta Base.
 */
export function cssDelTema(colores: ColoresPublicos | undefined): string {
  const valido = colores && esHexValido(colores.color_marca) && esHexValido(colores.color_acento)
  const tema = generarTema(valido ? { marca: colores.color_marca, acento: colores.color_acento } : PALETA_BASE)
  return temaACss(tema, 'html:root[data-theme="dark"]').replace(/^:root \{/, 'html:root {')
}

/** Lee los colores efectivos de `v_public_tema` (DB-048); ante cualquier falla, `undefined` (paleta Base). */
export async function leerColoresTema(sql: Sql): Promise<ColoresPublicos | undefined> {
  try {
    const filas = await sql<ColoresPublicos[]>`SELECT color_marca, color_acento FROM v_public_tema`
    return filas[0]
  } catch {
    return undefined
  }
}
