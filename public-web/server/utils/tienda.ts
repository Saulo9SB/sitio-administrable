import { createError } from 'h3'
import type { Sql } from './db'

/** PUB-013: caché de las rutas de lectura de la tienda. */
export const CACHE_TIENDA_SEGUNDOS = 60

export interface SucursalPublica {
  id: string
  abreviatura: string
  nombre: string
  direccion: string | null
  telefono: string | null
  horario: string | null
  mapaUrl: string | null
  codigoPostal: string | null
}

export interface CategoriaPublica {
  slug: string
  nombre: string
  orden: number
  mostrarEnMenu: boolean
  productos: number
}

export interface MarcaPublica {
  slug: string
  nombre: string
  productos: number
}

export interface TiendaPublica {
  abierta: boolean
  mensajeCerrada: string | null
  umbralPocasExistencias: number
  whatsappPedidos: string | null
  metodosPago: { clave: string; nombre: string; vencimientoMinutos: number | null }[]
}

const servicioNoDisponible = () =>
  createError({ statusCode: 503, statusMessage: 'Servicio no disponible', data: { code: 'bd_no_disponible' } })

/** Ejecuta la consulta; cualquier falla de la BD es un 503 controlado. */
async function consultar<T>(fn: () => Promise<T>): Promise<T> {
  try {
    return await fn()
  } catch (e) {
    if ((e as { statusCode?: number }).statusCode) throw e
    throw servicioNoDisponible()
  }
}

export const sucursales = (sql: Sql) =>
  consultar(() => sql<SucursalPublica[]>`
    SELECT id, abreviatura, nombre, direccion, telefono, horario, mapa_url AS "mapaUrl", codigo_postal AS "codigoPostal"
      FROM v_public_sucursal ORDER BY nombre`)

export const categorias = (sql: Sql) =>
  consultar(async () =>
    (await sql<CategoriaPublica[]>`
      SELECT slug, nombre, orden, mostrar_en_menu AS "mostrarEnMenu", productos::int AS productos
        FROM v_public_categoria ORDER BY orden, nombre`).map((c) => ({ ...c })),
  )

export const marcas = (sql: Sql) =>
  consultar(() => sql<MarcaPublica[]>`SELECT slug, nombre, productos::int AS productos FROM v_public_marca ORDER BY orden, nombre`)

export const tienda = (sql: Sql) =>
  consultar(async (): Promise<TiendaPublica> => {
    const [t] = await sql<{ tienda_abierta: boolean; mensaje_cerrada: string | null; umbral: string; whatsapp: string | null }[]>`
      SELECT tienda_abierta, mensaje_cerrada, umbral_pocas_existencias AS umbral, whatsapp_pedidos AS whatsapp FROM v_public_tienda`
    const metodos = await sql<{ clave: string; nombre: string; vencimientoMinutos: number | null }[]>`
      SELECT clave, nombre, vencimiento_minutos AS "vencimientoMinutos" FROM v_public_metodo_pago ORDER BY orden`
    if (!t) throw servicioNoDisponible()
    return {
      abierta: t.tienda_abierta,
      mensajeCerrada: t.mensaje_cerrada,
      umbralPocasExistencias: Number(t.umbral),
      whatsappPedidos: t.whatsapp,
      metodosPago: metodos.map((m) => ({ ...m })),
    }
  })

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

export interface ZonaEntregaPublica {
  id: string
  nombre: string
  costo: number
  minimoCompra: number
}

/**
 * Zonas de entrega activas de una sucursal activa (PUB-026), de v_public_zona_entrega.
 * Sucursal desconocida o inactiva → 404.
 */
export const zonasEntrega = (sql: Sql, sucursal: string | undefined) =>
  consultar(async (): Promise<ZonaEntregaPublica[]> => {
    if (!sucursal || !UUID.test(sucursal)) {
      throw createError({ statusCode: 404, statusMessage: 'Sucursal no encontrada' })
    }
    const [existe] = await sql<{ id: string }[]>`SELECT id FROM v_public_sucursal WHERE id = ${sucursal}`
    if (!existe) throw createError({ statusCode: 404, statusMessage: 'Sucursal no encontrada' })
    const filas = await sql<{ id: string; nombre: string; costo: string; minimo_compra: string }[]>`
      SELECT id, nombre, costo, minimo_compra FROM v_public_zona_entrega WHERE sucursal_id = ${sucursal} ORDER BY nombre`
    return filas.map((z) => ({ id: z.id, nombre: z.nombre, costo: Number(z.costo), minimoCompra: Number(z.minimo_compra) }))
  })
