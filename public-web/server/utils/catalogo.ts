import { createError } from 'h3'
import type { Sql } from './db'

/** PUB-014/PUB-015: catálogo público. Caché corta: el disponible cambia con cada pedido. */
export const CACHE_CATALOGO_SEGUNDOS = 30
export const POR_PAGINA = 24
export const ORDENES = ['relevancia', 'precio_asc', 'precio_desc', 'nombre'] as const
export type Orden = (typeof ORDENES)[number]

export interface ParametrosCatalogo {
  sucursal: string | null
  q: string | null
  categoria: string | null
  marca: string | null
  orden: Orden
  pagina: number
}

export interface ImagenProducto {
  key: string
  alt: string
  width: number
  height: number
}

export interface Unidad {
  abreviatura: string
  decimales: number
  cantidadMinima: number
  incremento: number
}

export interface Etiqueta {
  slug: string
  nombre: string
}

export interface ProductoResumen {
  slug: string
  nombre: string
  descripcionCorta: string | null
  precio: number
  unidad: Unidad
  disponible: number
  imagen: ImagenProducto | null
  categorias: Etiqueta[]
  marcas: Etiqueta[]
}

export interface PaginaProductos {
  productos: ProductoResumen[]
  total: number
  pagina: number
  porPagina: number
}

export interface ProductoDetalle extends Omit<ProductoResumen, 'imagen'> {
  descripcion: string | null
  unidadNombre: string
  unidadNombrePlural: string
  imagenes: ImagenProducto[]
}

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const SLUG = /^[a-z0-9]+(?:-[a-z0-9]+)*$/

const invalido = (campo: string, mensaje: string) =>
  createError({
    statusCode: 400,
    statusMessage: 'Parámetro inválido',
    data: { code: 'parametro_invalido', campo, mensaje },
  })

const texto = (v: unknown) => (typeof v === 'string' && v.trim() ? v.trim() : null)

/** Valida la consulta de /api/products. Página negativa o no entera, orden desconocido → 400. */
export function parametrosCatalogo(query: Record<string, unknown>): ParametrosCatalogo {
  const sucursal = texto(query.sucursal)
  if (sucursal && !UUID.test(sucursal)) throw invalido('sucursal', 'La sucursal no es válida.')
  const orden = texto(query.orden) ?? (texto(query.q) ? 'relevancia' : 'nombre')
  if (!(ORDENES as readonly string[]).includes(orden)) throw invalido('orden', 'El orden no es válido.')
  const crudo = texto(query.pagina) ?? '1'
  if (!/^\d{1,5}$/.test(crudo) || Number(crudo) < 1) {
    throw invalido('pagina', 'La página debe ser un número desde 1.')
  }
  const slug = (campo: string) => {
    const v = texto(query[campo])?.toLowerCase() ?? null
    if (v && !SLUG.test(v)) throw invalido(campo, 'El valor no es válido.')
    return v
  }
  return {
    sucursal: sucursal?.toLowerCase() ?? null,
    q: texto(query.q)?.slice(0, 100) ?? null,
    categoria: slug('categoria'),
    marca: slug('marca'),
    orden: orden as Orden,
    pagina: Number(crudo),
  }
}

/** Ejecuta la consulta; cualquier falla de la BD es un 503 controlado. */
async function consultar<T>(fn: () => Promise<T>): Promise<T> {
  try {
    return await fn()
  } catch (e) {
    if ((e as { statusCode?: number }).statusCode) throw e
    throw createError({
      statusCode: 503,
      statusMessage: 'Servicio no disponible',
      data: { code: 'bd_no_disponible' },
    })
  }
}

interface FilaUnidad {
  unidad_abreviatura: string
  unidad_decimales: number
  unidad_cantidad_minima: string
  unidad_incremento: string
}

interface FilaResumen extends FilaUnidad {
  slug: string
  nombre: string
  descripcion_corta: string | null
  precio: string
  disponible: string
  imagen: ImagenProducto | null
  categorias: Etiqueta[]
  marcas: Etiqueta[]
  total: string
}

interface FilaDetalle extends Omit<FilaResumen, 'imagen' | 'total'> {
  descripcion: string | null
  unidad_nombre: string
  unidad_nombre_plural: string
  imagenes: ImagenProducto[]
}

const unidad = (f: FilaUnidad): Unidad => ({
  abreviatura: f.unidad_abreviatura,
  decimales: Number(f.unidad_decimales),
  cantidadMinima: Number(f.unidad_cantidad_minima),
  incremento: Number(f.unidad_incremento),
})

/** Lista paginada (24) con el disponible de la sucursal elegida; la búsqueda la hace la BD. */
export const productos = (sql: Sql, p: ParametrosCatalogo) =>
  consultar(async (): Promise<PaginaProductos> => {
    const filas = await sql<FilaResumen[]>`
      SELECT * FROM fn_public_productos(${p.q}, ${p.categoria}, ${p.marca}, ${p.sucursal}::uuid, ${p.orden},
                                        ${POR_PAGINA}, ${(p.pagina - 1) * POR_PAGINA})`
    return {
      productos: filas.map((f) => ({
        slug: f.slug,
        nombre: f.nombre,
        descripcionCorta: f.descripcion_corta,
        precio: Number(f.precio),
        unidad: unidad(f),
        disponible: Number(f.disponible),
        imagen: f.imagen ?? null,
        categorias: f.categorias,
        marcas: f.marcas,
      })),
      total: filas[0] ? Number(filas[0].total) : 0,
      pagina: p.pagina,
      porPagina: POR_PAGINA,
    }
  })

/** Ficha de un producto publicado; si no lo está (o no existe) → 404. */
export const producto = (sql: Sql, slug: string, sucursal: string | null) =>
  consultar(async (): Promise<ProductoDetalle> => {
    const noEncontrado = createError({ statusCode: 404, statusMessage: 'Producto no encontrado' })
    if (!SLUG.test(slug)) throw noEncontrado
    if (sucursal && !UUID.test(sucursal)) throw invalido('sucursal', 'La sucursal no es válida.')
    const [f] = await sql<FilaDetalle[]>`
      SELECT p.slug, p.nombre, p.descripcion_corta, p.descripcion, p.precio, p.unidad_abreviatura, p.unidad_nombre,
             p.unidad_nombre_plural, p.unidad_decimales, p.unidad_cantidad_minima, p.unidad_incremento,
             CASE WHEN ${sucursal}::uuid IS NULL THEN p.disponible ELSE coalesce(d.disponible, 0) END AS disponible,
             p.imagenes, p.categorias, p.marcas
        FROM v_public_producto p
        LEFT JOIN v_public_disponibilidad d ON d.producto_id = p.id AND d.sucursal_id = ${sucursal}::uuid
       WHERE p.slug = ${slug}`
    if (!f) throw noEncontrado
    return {
      slug: f.slug,
      nombre: f.nombre,
      descripcionCorta: f.descripcion_corta,
      descripcion: f.descripcion,
      precio: Number(f.precio),
      unidad: unidad(f),
      unidadNombre: f.unidad_nombre,
      unidadNombrePlural: f.unidad_nombre_plural,
      disponible: Number(f.disponible),
      imagenes: f.imagenes.slice(0, 5),
      categorias: f.categorias,
      marcas: f.marcas,
    }
  })
