import { createError } from 'h3'
import type { Sql } from './db'

/**
 * PUB-023: revisa el carrito contra los datos actuales (precio, disponible de la sucursal y si el
 * producto sigue publicado). No cambia nada: dice qué cambió para que el cliente lo vea antes de
 * pagar. El pedido vuelve a calcular todo en la BD (DB-036); esto solo evita sorpresas.
 */
export const MAXIMO_LINEAS = 50

export interface LineaEntrada {
  slug: string
  cantidad: number
  precio: number
}

export interface EntradaValidacion {
  sucursal: string
  lineas: LineaEntrada[]
}

export type Cambio = 'precio' | 'disponible' | 'no_disponible'

export interface LineaValidada {
  slug: string
  cantidad: number
  precio: number | null
  precioAnterior: number
  disponible: number
  cambios: Cambio[]
}

export interface ResultadoValidacion {
  lineas: LineaValidada[]
  hayCambios: boolean
}

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const SLUG = /^[a-z0-9]+(?:-[a-z0-9]+)*$/

const invalido = (mensaje: string) =>
  createError({ statusCode: 400, statusMessage: 'Carrito inválido', data: { code: 'carrito_invalido', mensaje } })

/** Valida la forma del cuerpo; cualquier cosa rara es un 400 sin tocar la BD. */
export function leerEntrada(cuerpo: unknown): EntradaValidacion {
  const c = cuerpo as Partial<EntradaValidacion> | null
  if (!c || typeof c.sucursal !== 'string' || !UUID.test(c.sucursal)) throw invalido('Falta la sucursal.')
  if (!Array.isArray(c.lineas) || c.lineas.length === 0) throw invalido('El carrito está vacío.')
  if (c.lineas.length > MAXIMO_LINEAS) throw invalido(`El carrito admite hasta ${MAXIMO_LINEAS} productos.`)
  const lineas = c.lineas.map((l: Partial<LineaEntrada>) => {
    if (
      !l ||
      typeof l.slug !== 'string' ||
      !SLUG.test(l.slug) ||
      typeof l.cantidad !== 'number' ||
      !(l.cantidad > 0) ||
      typeof l.precio !== 'number' ||
      !(l.precio >= 0)
    ) {
      throw invalido('Hay un producto con datos inválidos.')
    }
    return { slug: l.slug, cantidad: l.cantidad, precio: l.precio }
  })
  return { sucursal: c.sucursal.toLowerCase(), lineas }
}

/** Datos actuales de un producto publicado; ausente = ya no está a la venta. */
export interface Actual {
  slug: string
  precio: number
  disponible: number
}

/** Compara lo que tiene el cliente con lo actual. Puro, para probarlo sin BD. */
export function comparar(lineas: LineaEntrada[], actuales: Actual[]): ResultadoValidacion {
  const porSlug = new Map(actuales.map((a) => [a.slug, a]))
  const resultado = lineas.map((l): LineaValidada => {
    const a = porSlug.get(l.slug)
    if (!a) {
      return { slug: l.slug, cantidad: l.cantidad, precio: null, precioAnterior: l.precio, disponible: 0, cambios: ['no_disponible'] }
    }
    const cambios: Cambio[] = []
    if (Math.abs(a.precio - l.precio) >= 0.005) cambios.push('precio')
    if (a.disponible < l.cantidad) cambios.push('disponible')
    return { slug: l.slug, cantidad: l.cantidad, precio: a.precio, precioAnterior: l.precio, disponible: a.disponible, cambios }
  })
  return { lineas: resultado, hayCambios: resultado.some((l) => l.cambios.length > 0) }
}

export async function validarCarrito(sql: Sql, entrada: EntradaValidacion): Promise<ResultadoValidacion> {
  let filas: { slug: string; precio: string; disponible: string }[]
  try {
    filas = await sql<{ slug: string; precio: string; disponible: string }[]>`
      SELECT p.slug, p.precio, coalesce(d.disponible, 0) AS disponible
        FROM v_public_producto p
        LEFT JOIN v_public_disponibilidad d ON d.producto_id = p.id AND d.sucursal_id = ${entrada.sucursal}::uuid
       WHERE p.slug = ANY(${entrada.lineas.map((l) => l.slug)})`
  } catch {
    throw createError({ statusCode: 503, statusMessage: 'Servicio no disponible', data: { code: 'bd_no_disponible' } })
  }
  return comparar(
    entrada.lineas,
    filas.map((f) => ({ slug: f.slug, precio: Number(f.precio), disponible: Number(f.disponible) })),
  )
}
