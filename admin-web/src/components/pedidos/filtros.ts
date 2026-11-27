import type { LocationQuery, LocationQueryRaw } from 'vue-router'

/**
 * ADM-030: filtros de la lista de pedidos (RF-O02). Viven en la URL para que la vista se pueda
 * compartir, recargar o volver con "Atrás" sin perder lo elegido. Lo que no es válido se ignora.
 */
export interface FiltrosPedidos {
  q: string
  estadoPago: string | null
  estadoEntrega: string | null
  tipoEntrega: string | null
  metodo: string | null
  desde: string | null
  hasta: string | null
  pagina: number
  tamano: number
}

export const ESTADOS_PAGO = [
  'pendiente',
  'pagado',
  'vencido',
  'pagado_tras_vencimiento',
  'reembolsado',
] as const
export const ESTADOS_ENTREGA = [
  'nuevo',
  'en_preparacion',
  'listo_para_recoger',
  'en_camino',
  'entregado',
  'cancelado',
] as const
export const TIPOS_ENTREGA = ['recoger', 'domicilio'] as const
export const METODOS = ['tarjeta', 'efectivo_mostrador', 'efectivo_domicilio', 'spei'] as const
export const TAMANOS = [25, 50, 100] as const

export const ETIQUETA_TIPO: Record<string, string> = {
  recoger: 'Recoger',
  domicilio: 'A domicilio',
}
export const ETIQUETA_METODO: Record<string, string> = {
  tarjeta: 'Tarjeta',
  efectivo_mostrador: 'Efectivo en mostrador',
  efectivo_domicilio: 'Efectivo a domicilio',
  spei: 'SPEI',
}

const FECHA = /^\d{4}-\d{2}-\d{2}$/

type Valor = LocationQuery[string] | undefined

const uno = (v: Valor) => (Array.isArray(v) ? v[0] : v) ?? null
const deLista = (v: Valor, lista: readonly string[]) => {
  const x = uno(v)
  return x && lista.includes(x) ? x : null
}
const fecha = (v: Valor) => {
  const x = uno(v)
  return x && FECHA.test(x) ? x : null
}

export function leerFiltros(query: LocationQuery): FiltrosPedidos {
  const pagina = Number(uno(query.pagina))
  const tamano = Number(uno(query.tamano))
  return {
    q: (uno(query.q) ?? '').slice(0, 100),
    estadoPago: deLista(query.estadoPago, ESTADOS_PAGO),
    estadoEntrega: deLista(query.estadoEntrega, ESTADOS_ENTREGA),
    tipoEntrega: deLista(query.tipoEntrega, TIPOS_ENTREGA),
    metodo: deLista(query.metodo, METODOS),
    desde: fecha(query.desde),
    hasta: fecha(query.hasta),
    pagina: Number.isInteger(pagina) && pagina > 0 ? pagina : 1,
    tamano: (TAMANOS as readonly number[]).includes(tamano) ? tamano : 25,
  }
}

/** Solo lo que difiere del valor por omisión, para URLs cortas. */
export function aQuery(f: FiltrosPedidos): LocationQueryRaw {
  const q: LocationQueryRaw = {}
  if (f.q.trim()) q.q = f.q.trim()
  for (const k of [
    'estadoPago',
    'estadoEntrega',
    'tipoEntrega',
    'metodo',
    'desde',
    'hasta',
  ] as const) {
    if (f[k]) q[k] = f[k]
  }
  if (f.pagina !== 1) q.pagina = String(f.pagina)
  if (f.tamano !== 25) q.tamano = String(f.tamano)
  return q
}

/** Parámetros de GET /api/admin/orders (API-050). */
export function aParametros(f: FiltrosPedidos): URLSearchParams {
  const p = new URLSearchParams({ pagina: String(f.pagina), tamano: String(f.tamano) })
  for (const [k, v] of Object.entries(aQuery(f))) {
    if (k !== 'pagina' && k !== 'tamano' && typeof v === 'string') p.set(k, v)
  }
  return p
}

export const hayFiltros = (f: FiltrosPedidos) =>
  Object.keys(aQuery({ ...f, pagina: 1, tamano: 25 })).length > 0

/** Hoy en la hora del negocio (Centro de México), como AAAA-MM-DD (ADM-035). */
export const hoyNegocio = (ahora = new Date()) =>
  new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Mexico_City' }).format(ahora)
