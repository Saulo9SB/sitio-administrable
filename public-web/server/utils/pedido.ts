import { createError } from 'h3'
import type { Sql } from './db'

/** PUB-032: el token del enlace de seguimiento (DB-040 valida lo mismo). */
const TOKEN = /^[A-Za-z0-9_-]{32,64}$/

export interface LineaSeguimiento {
  nombre: string
  sku: string
  unidad: string
  precio: number
  cantidad: number
  subtotal: number
}

export interface InstruccionesPedido {
  sucursal?: { nombre?: string; direccion?: string; horario?: string; telefono?: string; mapaUrl?: string }
  zona?: string
  direccion?: { colonia?: string; cp?: string }
  spei?: { banco?: string; titular?: string; clabe?: string }
}

export interface PedidoSeguimiento {
  folio: string
  creadoAt: string
  clienteNombre: string
  lineas: LineaSeguimiento[]
  subtotal: number
  envio: number
  total: number
  tipoEntrega: string
  metodoPago: string
  estadoPago: string
  estadoEntrega: string
  expiraAt: string | null
  pagadoAt: string | null
  instrucciones: InstruccionesPedido
}

interface Fila {
  folio: string | number
  created_at: Date | string
  cliente_nombre: string
  lineas: LineaSeguimiento[] | null
  subtotal: string | number
  envio: string | number
  total: string | number
  tipo_entrega: string
  metodo_pago: string
  estado_pago: string
  estado_entrega: string
  expires_at: Date | string | null
  paid_at: Date | string | null
  instrucciones: InstruccionesPedido | null
}

const fecha = (v: Date | string | null) => (v == null ? null : new Date(v).toISOString())

/** Folio visible F-000123 (como Pedido.Formatear del backend). */
export const formatearFolio = (folio: string | number) => `F-${String(folio).padStart(6, '0')}`

/** Mismo mensaje para un token mal formado o inexistente: no se distingue cuál fue. */
const noEncontrado = () => createError({ statusCode: 404, statusMessage: 'Pedido no encontrado', data: { code: 'pedido_no_encontrado' } })

/**
 * PUB-032: pedido por su token (fn_consultar_pedido_token, DB-040). Solo lo que el comprador
 * necesita: nada de teléfono, calle ni datos fiscales. Token inválido o desconocido → 404;
 * BD caída → 503 sin detalles.
 */
export async function consultarPedido(sql: Sql, token: string | undefined): Promise<PedidoSeguimiento> {
  if (!token || !TOKEN.test(token)) throw noEncontrado()
  let filas: Fila[]
  try {
    filas = await sql<Fila[]>`SELECT * FROM fn_consultar_pedido_token(${token})`
  } catch {
    throw createError({ statusCode: 503, statusMessage: 'Servicio no disponible', data: { code: 'bd_no_disponible' } })
  }
  const [p] = filas
  if (!p) throw noEncontrado()
  return {
    folio: formatearFolio(p.folio),
    creadoAt: fecha(p.created_at)!,
    clienteNombre: p.cliente_nombre,
    lineas: (p.lineas ?? []).map((l) => ({ ...l, precio: Number(l.precio), cantidad: Number(l.cantidad), subtotal: Number(l.subtotal) })),
    subtotal: Number(p.subtotal),
    envio: Number(p.envio),
    total: Number(p.total),
    tipoEntrega: p.tipo_entrega,
    metodoPago: p.metodo_pago,
    estadoPago: p.estado_pago,
    estadoEntrega: p.estado_entrega,
    expiraAt: fecha(p.expires_at),
    pagadoAt: fecha(p.paid_at),
    instrucciones: p.instrucciones ?? {},
  }
}
