import type { LocationQuery, LocationQueryRaw } from 'vue-router'

/**
 * ADM-021: filtros de la lista de productos (API-037). Viven en la URL para compartir, recargar o
 * volver con "Atrás" sin perderlos. Lo que no es válido se ignora.
 */
export interface FiltrosProductos {
  q: string
  estado: string | null
  categoria: string | null
  marca: string | null
  /** Un campo de `faltantes` de la API ("le falta…"). */
  falta: string | null
  /** `agotado` (disponible ≤ 0) o `pocas` (disponible > 0 y ≤ mínimo). */
  existencias: 'agotado' | 'pocas' | null
  pagina: number
  tamano: number
}

/** Renglón de `GET /products` (`ProductoResumen`). */
export interface ProductoResumen {
  id: string
  sku: string
  codigoBarras: string | null
  nombre: string
  estado: string
  precio: number | null
  imagenPrincipal: string | null
  categoriaPrincipalId: string | null
  categoriaPrincipal: string | null
  disponible: number
  faltantes: string[]
  updatedAt: string
}

export const ESTADOS_PRODUCTO = ['borrador', 'publicado', 'inactivo'] as const
/** Mismos nombres que `ProductosLista.CamposFaltantes` en la API. */
export const CAMPOS_FALTANTES = [
  'precio',
  'categoriaPrincipal',
  'claveProdServ',
  'unidadMedida',
  'objetoImpuesto',
  'imagenPrincipal',
] as const
export const TAMANOS = [25, 50, 100] as const

const UUID = /^[0-9a-f-]{36}$/i
/** EAN-8, UPC-A (12), EAN-13 o GTIN-14: lo que entrega un lector al escanear. */
const CODIGO_BARRAS = /^\d{8}$|^\d{12,14}$/

type Valor = LocationQuery[string] | undefined
const uno = (v: Valor) => (Array.isArray(v) ? v[0] : v) ?? null
const deLista = <T extends string>(v: Valor, lista: readonly T[]): T | null => {
  const x = uno(v)
  return x && (lista as readonly string[]).includes(x) ? (x as T) : null
}
const id = (v: Valor) => {
  const x = uno(v)
  return x && UUID.test(x) ? x : null
}

export function leerFiltros(query: LocationQuery): FiltrosProductos {
  const pagina = Number(uno(query.pagina))
  const tamano = Number(uno(query.tamano))
  return {
    q: (uno(query.q) ?? '').slice(0, 100),
    estado: deLista(query.estado, ESTADOS_PRODUCTO),
    categoria: id(query.categoria),
    marca: id(query.marca),
    falta: deLista(query.falta, CAMPOS_FALTANTES),
    existencias: deLista(query.existencias, ['agotado', 'pocas'] as const),
    pagina: Number.isInteger(pagina) && pagina > 0 ? pagina : 1,
    tamano: (TAMANOS as readonly number[]).includes(tamano) ? tamano : 25,
  }
}

/** Solo lo que difiere del valor por omisión, para URLs cortas. */
export function aQuery(f: FiltrosProductos): LocationQueryRaw {
  const q: LocationQueryRaw = {}
  if (f.q.trim()) q.q = f.q.trim()
  for (const k of ['estado', 'categoria', 'marca', 'falta', 'existencias'] as const) {
    if (f[k]) q[k] = f[k]
  }
  if (f.pagina > 1) q.pagina = String(f.pagina)
  if (f.tamano !== 25) q.tamano = String(f.tamano)
  return q
}

/** Parámetros de `GET /products`: `existencias` se traduce a `agotado=true` o `pocas=true`. */
export function aParametros(f: FiltrosProductos): URLSearchParams {
  const p = new URLSearchParams()
  if (f.q.trim()) p.set('q', f.q.trim())
  for (const k of ['estado', 'categoria', 'marca', 'falta'] as const) {
    const v = f[k]
    if (v) p.set(k, v)
  }
  if (f.existencias === 'agotado') p.set('agotado', 'true')
  if (f.existencias === 'pocas') p.set('pocas', 'true')
  p.set('pagina', String(f.pagina))
  p.set('tamano', String(f.tamano))
  return p
}

export const hayFiltros = (f: FiltrosProductos) =>
  Boolean(f.q.trim() || f.estado || f.categoria || f.marca || f.falta || f.existencias)

/** ¿Parece un código escaneado (y no un nombre o un SKU)? */
export const esCodigoBarras = (texto: string) => CODIGO_BARRAS.test(texto.trim())

/** El producto cuyo código de barras es exactamente el escaneado (la búsqueda de la API es por "contiene"). */
export function productoDelCodigo(
  codigo: string,
  productos: readonly ProductoResumen[],
): ProductoResumen | null {
  const c = codigo.trim()
  return productos.find((p) => p.codigoBarras === c) ?? null
}
