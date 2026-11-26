import { createError } from 'h3'
import type { Sql } from './db'

/** PUB-034: colonias de un código postal para la dirección de entrega. El catálogo casi no cambia. */
export const CACHE_CP_SEGUNDOS = 24 * 60 * 60

export interface CodigoPostalPublico {
  cp: string
  municipio: string
  estado: string
  ciudad: string | null
  colonias: { nombre: string; tipo: string }[]
}

interface Fila {
  asentamiento: string
  tipo_asentamiento: string
  municipio: string
  estado: string
  ciudad: string | null
}

/** CP con formato inválido → 400; CP que no está en el catálogo → 404. */
export async function codigoPostal(sql: Sql, cp: string | undefined): Promise<CodigoPostalPublico> {
  if (!cp || !/^\d{5}$/.test(cp)) {
    throw createError({ statusCode: 400, statusMessage: 'Código postal inválido', data: { code: 'cp_invalido' } })
  }
  let filas: Fila[]
  try {
    filas = await sql<Fila[]>`
      SELECT asentamiento, tipo_asentamiento, municipio, estado, ciudad
        FROM v_public_codigo_postal WHERE cp = ${cp} ORDER BY asentamiento`
  } catch {
    throw createError({ statusCode: 503, statusMessage: 'Servicio no disponible', data: { code: 'bd_no_disponible' } })
  }
  const [f] = filas
  if (!f) throw createError({ statusCode: 404, statusMessage: 'Código postal no encontrado', data: { code: 'cp_no_encontrado' } })
  return {
    cp,
    municipio: f.municipio,
    estado: f.estado,
    ciudad: f.ciudad,
    colonias: filas.map((x) => ({ nombre: x.asentamiento, tipo: x.tipo_asentamiento })),
  }
}
