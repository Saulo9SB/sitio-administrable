import { createError } from 'h3'
import type { Sql } from './db'

/** PUB-028: catálogos del SAT para "Necesito factura". Casi no cambian: caché de un día. */
export const CACHE_SAT_SEGUNDOS = 24 * 60 * 60

export interface OpcionSat {
  clave: string
  descripcion: string
  fisica: boolean
  moral: boolean
}

export interface CatalogosFiscales {
  regimenes: (OpcionSat & { usos: string[] })[]
  usos: OpcionSat[]
}

export async function catalogosFiscales(sql: Sql): Promise<CatalogosFiscales> {
  try {
    const regimenes = await sql<{ clave: string; descripcion: string; aplica_fisica: boolean; aplica_moral: boolean; usos: string[] }[]>`
      SELECT clave, descripcion, aplica_fisica, aplica_moral, usos FROM v_public_regimen_fiscal ORDER BY clave`
    const usos = await sql<{ clave: string; descripcion: string; aplica_fisica: boolean; aplica_moral: boolean }[]>`
      SELECT clave, descripcion, aplica_fisica, aplica_moral FROM v_public_uso_cfdi ORDER BY clave`
    const opcion = (r: { clave: string; descripcion: string; aplica_fisica: boolean; aplica_moral: boolean }): OpcionSat => ({
      clave: r.clave,
      descripcion: r.descripcion,
      fisica: r.aplica_fisica,
      moral: r.aplica_moral,
    })
    return {
      regimenes: regimenes.map((r) => ({ ...opcion(r), usos: r.usos ?? [] })),
      usos: usos.map(opcion),
    }
  } catch {
    throw createError({ statusCode: 503, statusMessage: 'Servicio no disponible', data: { code: 'bd_no_disponible' } })
  }
}
