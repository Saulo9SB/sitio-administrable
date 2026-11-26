/** PUB-018: filtros del catálogo reflejados en la URL (compartible). */
export const ORDENES = [
  { valor: 'relevancia', etiqueta: 'Más relevantes' },
  { valor: 'nombre', etiqueta: 'Nombre (A–Z)' },
  { valor: 'precio_asc', etiqueta: 'Precio: menor a mayor' },
  { valor: 'precio_desc', etiqueta: 'Precio: mayor a menor' },
] as const

export type Orden = (typeof ORDENES)[number]['valor']

export interface FiltrosCatalogo {
  q: string
  categoria: string
  marca: string
  orden: Orden | ''
}

export interface ImagenProducto {
  key: string
  alt: string
  width: number
  height: number
}

export interface ProductoResumen {
  slug: string
  nombre: string
  descripcionCorta: string | null
  precio: number
  unidad: { abreviatura: string; decimales: number; cantidadMinima: number; incremento: number }
  disponible: number
  imagen: ImagenProducto | null
  categorias: { slug: string; nombre: string }[]
  marcas: { slug: string; nombre: string }[]
}

export interface PaginaProductos {
  productos: ProductoResumen[]
  total: number
  pagina: number
  porPagina: number
}

const uno = (v: unknown) => (Array.isArray(v) ? v[0] : v)
const texto = (v: unknown) => (typeof uno(v) === 'string' ? (uno(v) as string).trim() : '')

/** Lee los filtros de `route.query`; un orden desconocido se ignora (la API lo rechazaría). */
export function filtrosDesdeRuta(query: Record<string, unknown>): FiltrosCatalogo {
  const orden = texto(query.orden)
  return {
    q: texto(query.q).slice(0, 100),
    categoria: texto(query.categoria),
    marca: texto(query.marca),
    orden: ORDENES.some((o) => o.valor === orden) ? (orden as Orden) : '',
  }
}

/** Query de la URL sin valores vacíos: `/productos?categoria=ramos&orden=precio_asc`. */
export function rutaDesdeFiltros(f: FiltrosCatalogo): Record<string, string> {
  const q: Record<string, string> = {}
  for (const [k, v] of Object.entries(f)) if (v) q[k] = v
  return q
}

export const hayFiltros = (f: FiltrosCatalogo) => !!(f.q || f.categoria || f.marca)

const moneda = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })
export const formatearPrecio = (n: number) => moneda.format(n)

export type EstadoExistencia = 'agotado' | 'pocas' | 'disponible'

/** Agotado si no alcanza para la cantidad mínima; "últimas" si queda en el umbral o menos. */
export function estadoExistencia(p: Pick<ProductoResumen, 'disponible' | 'unidad'>, umbral: number): EstadoExistencia {
  if (p.disponible < p.unidad.cantidadMinima || p.disponible <= 0) return 'agotado'
  if (umbral > 0 && p.disponible <= umbral) return 'pocas'
  return 'disponible'
}

/** Respuesta de GET /api/products/{slug} (PUB-015). */
export interface ProductoDetalle extends Omit<ProductoResumen, 'imagen'> {
  descripcion: string | null
  unidadNombre: string
  unidadNombrePlural: string
  imagenes: ImagenProducto[]
}

/** Descripción para buscadores y redes: la corta, o el inicio de la larga, hasta 160 caracteres. */
export function descripcionSeo(p: Pick<ProductoDetalle, 'descripcionCorta' | 'descripcion' | 'nombre'>): string {
  const texto = (p.descripcionCorta || p.descripcion || p.nombre).replace(/\s+/g, ' ').trim()
  return texto.length <= 160 ? texto : `${texto.slice(0, 157).trimEnd()}…`
}
