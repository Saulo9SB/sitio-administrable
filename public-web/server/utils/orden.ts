import { createError } from 'h3'
import { MAXIMO_LINEAS } from './carrito'
import type { Sql } from './db'

/**
 * POST /api/orders (PUB-030): único punto de escritura pública. El servidor solo revisa la forma
 * del cuerpo y Turnstile; precios, envío, mínimo, existencias y límites los decide fn_crear_pedido
 * (DB-035 a DB-039) en una sola transacción. Nunca se toman precios ni totales del navegador.
 */

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const SLUG = /^[a-z0-9]+(?:-[a-z0-9]+)*$/
const METODOS = ['tarjeta', 'efectivo_mostrador', 'efectivo_domicilio', 'spei'] as const
const TEXTO_MAXIMO = 500

export type MetodoPago = (typeof METODOS)[number]

export interface EntradaPedido {
  sucursal: string
  entrega: 'recoger' | 'domicilio'
  zona: string | null
  metodo: MetodoPago
  nombre: string
  telefono: string
  correo: string | null
  notas: string | null
  direccion: Record<string, string | null> | null
  factura: boolean
  datosFactura: Record<string, string | null> | null
  lineas: { slug: string; cantidad: number }[]
  turnstile: string
}

const invalido = (mensaje: string) =>
  createError({ statusCode: 400, statusMessage: 'Pedido inválido', data: { code: 'pedido_invalido', mensaje } })

const texto = (v: unknown, max = TEXTO_MAXIMO): string | null => {
  if (v == null || v === '') return null
  if (typeof v !== 'string' || v.length > max) throw invalido('Hay un dato con formato inválido.')
  return v.trim() || null
}

/** Objeto plano de textos cortos (dirección, datos fiscales); nada anidado. */
const objetoTextos = (v: unknown): Record<string, string | null> | null => {
  if (v == null) return null
  if (typeof v !== 'object' || Array.isArray(v)) throw invalido('Hay un dato con formato inválido.')
  const entradas = Object.entries(v as Record<string, unknown>)
  if (entradas.length > 15) throw invalido('Hay un dato con formato inválido.')
  return Object.fromEntries(entradas.map(([k, x]) => [k, texto(x, 300)]))
}

/** Forma del cuerpo; cualquier cosa rara es un 400 sin tocar la BD ni Cloudflare. */
export function leerPedido(cuerpo: unknown): EntradaPedido {
  const c = cuerpo as Record<string, unknown> | null
  if (!c || typeof c !== 'object') throw invalido('El pedido está vacío.')
  if (typeof c.sucursal !== 'string' || !UUID.test(c.sucursal)) throw invalido('Falta la sucursal.')
  if (c.entrega !== 'recoger' && c.entrega !== 'domicilio') throw invalido('Elige la forma de entrega.')
  const zona = c.entrega === 'domicilio' ? c.zona : null
  if (zona != null && (typeof zona !== 'string' || !UUID.test(zona))) throw invalido('La zona no es válida.')
  if (typeof c.metodo !== 'string' || !(METODOS as readonly string[]).includes(c.metodo)) {
    throw invalido('Elige un método de pago.')
  }
  if (!Array.isArray(c.lineas) || c.lineas.length === 0) throw invalido('El carrito está vacío.')
  if (c.lineas.length > MAXIMO_LINEAS) throw invalido(`El carrito admite hasta ${MAXIMO_LINEAS} productos.`)
  const lineas = c.lineas.map((l: { slug?: unknown; cantidad?: unknown } | null) => {
    if (!l || typeof l.slug !== 'string' || !SLUG.test(l.slug) || typeof l.cantidad !== 'number' || !(l.cantidad > 0)) {
      throw invalido('Hay un producto con datos inválidos.')
    }
    return { slug: l.slug, cantidad: l.cantidad }
  })
  if (new Set(lineas.map((l) => l.slug)).size !== lineas.length) throw invalido('Hay productos repetidos.')
  if (typeof c.turnstile !== 'string' || !c.turnstile) throw invalido('Falta la verificación de seguridad.')
  const factura = c.factura === true
  return {
    sucursal: c.sucursal.toLowerCase(),
    entrega: c.entrega,
    zona: zona ? zona.toLowerCase() : null,
    metodo: c.metodo as MetodoPago,
    nombre: texto(c.nombre, 150) ?? '',
    telefono: texto(c.telefono, 30) ?? '',
    correo: texto(c.correo, 254),
    notas: texto(c.notas),
    direccion: c.entrega === 'domicilio' ? objetoTextos(c.direccion) : null,
    factura,
    datosFactura: factura ? objetoTextos(c.datosFactura) : null,
    lineas,
    turnstile: c.turnstile,
  }
}

/** Errores de fn_crear_pedido (CONSTRAINT del RAISE) → código estable para el sitio. */
const CODIGOS: Record<string, string> = {
  sucursal_inactiva: 'sucursal_inactiva',
  tienda_cerrada: 'tienda_cerrada',
  metodo_inactivo: 'metodo_inactivo',
  metodo_entrega: 'metodo_inactivo',
  cliente_nombre_invalido: 'datos_invalidos',
  cliente_telefono_invalido: 'datos_invalidos',
  cliente_correo_invalido: 'datos_invalidos',
  entrega_invalida: 'datos_invalidos',
  direccion_invalida: 'datos_invalidos',
  datos_factura: 'datos_invalidos',
  rfc_invalido: 'datos_invalidos',
  lineas_vacias: 'carrito_vacio',
  zona_sucursal: 'zona_invalida',
  producto_no_publicado: 'producto_no_disponible',
  unidad_inactiva: 'producto_no_disponible',
  cantidad_invalida: 'cantidad_invalida',
  cantidad_paso_invalido: 'cantidad_invalida',
  minimo_no_alcanzado: 'minimo_no_alcanzado',
  limite_telefono: 'limite_pedidos',
  stock_insuficiente: 'stock_insuficiente',
}

interface ErrorPg {
  code?: string
  constraint_name?: string
  message?: string
}

/** Un check_violation conocido de la función es un 409 con su código y mensaje legible. */
export function mapearErrorPedido(e: unknown) {
  const pg = e as ErrorPg
  const codigo = pg?.code === '23514' && pg.constraint_name ? CODIGOS[pg.constraint_name.toLowerCase()] : undefined
  if (codigo) {
    return createError({ statusCode: 409, statusMessage: 'Pedido rechazado', data: { code: codigo, mensaje: pg.message } })
  }
  return createError({ statusCode: 503, statusMessage: 'Servicio no disponible', data: { code: 'bd_no_disponible' } })
}

export interface PedidoCreado {
  folio: string
  token: string
  total: number
  /** URL de pago de Mercado Pago (INT-002). Mientras no exista, null: se paga desde el seguimiento (PUB-035). */
  urlPago: string | null
}

export async function crearPedido(sql: Sql, p: EntradaPedido): Promise<PedidoCreado> {
  let ids: { id: string; slug: string }[]
  try {
    ids = await sql<{ id: string; slug: string }[]>`
      SELECT id, slug FROM v_public_producto WHERE slug = ANY(${p.lineas.map((l) => l.slug)})`
  } catch (e) {
    throw mapearErrorPedido(e)
  }
  const porSlug = new Map(ids.map((r) => [r.slug, r.id]))
  const faltante = p.lineas.find((l) => !porSlug.has(l.slug))
  if (faltante) {
    throw createError({
      statusCode: 409,
      statusMessage: 'Pedido rechazado',
      data: { code: 'producto_no_disponible', mensaje: 'Un producto ya no está a la venta.', slug: faltante.slug },
    })
  }

  const json = {
    sucursal: p.sucursal,
    entrega: p.entrega,
    zona: p.zona,
    metodo: p.metodo,
    nombre: p.nombre,
    telefono: p.telefono,
    correo: p.correo,
    notas: p.notas,
    direccion: p.direccion,
    factura: p.factura,
    datosFactura: p.datosFactura,
    lineas: p.lineas.map((l) => ({ producto: porSlug.get(l.slug), cantidad: l.cantidad })),
  }
  try {
    const [r] = await sql<{ folio: string; token: string; total: string }[]>`
      SELECT folio, token, total FROM fn_crear_pedido(${sql.json(json)})`
    if (!r) throw new Error('sin resultado')
    return { folio: String(r.folio), token: r.token, total: Number(r.total), urlPago: null }
  } catch (e) {
    throw mapearErrorPedido(e)
  }
}
