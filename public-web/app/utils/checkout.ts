/**
 * PUB-026/PUB-027: reglas del checkout que el cliente ve en vivo. Son solo ayuda: fn_crear_pedido
 * vuelve a validar todo en la BD (DB-035) y es la única autoridad sobre precios, envío y mínimo.
 */
import { formatearPrecio as pesos } from './catalogo'

export type TipoEntrega = 'recoger' | 'domicilio'

export interface ZonaEntrega {
  id: string
  nombre: string
  costo: number
  minimoCompra: number
}

export interface DatosContacto {
  nombre: string
  telefono: string
  correo: string
  notas: string
}

export interface Direccion {
  calle: string
  numero: string
  interior: string
  codigoPostal: string
  colonia: string
  municipio: string
  estado: string
  referencias: string
}

export type Errores<T> = Partial<Record<keyof T, string>>

/** Mismos límites que fn_crear_pedido y la tabla pedido. */
export const NOMBRE_MAXIMO = 150
export const NOTAS_MAXIMO = 500
const CORREO = /^[^@\s]+@[^@\s]+\.[^@\s]+$/

export const soloDigitos = (texto: string) => texto.replace(/\D/g, '')

export interface ResultadoEntrega {
  valido: boolean
  envio: number
  /** Monto que falta para la compra mínima de la zona; 0 si ya se alcanzó. */
  faltante: number
  mensaje: string | null
}

/**
 * Paso 1. Mostrador no cobra envío. Domicilio exige una zona de la sucursal y que el subtotal
 * alcance su compra mínima; si no, se dice cuánto falta.
 */
export function evaluarEntrega(
  tipo: TipoEntrega | null,
  zona: ZonaEntrega | null,
  subtotal: number,
): ResultadoEntrega {
  if (tipo === 'recoger') return { valido: true, envio: 0, faltante: 0, mensaje: null }
  if (tipo !== 'domicilio') return { valido: false, envio: 0, faltante: 0, mensaje: 'Elige cómo quieres recibir tu pedido.' }
  if (!zona) return { valido: false, envio: 0, faltante: 0, mensaje: 'Elige tu zona de entrega.' }
  const faltante = Math.max(0, Math.round((zona.minimoCompra - subtotal) * 100) / 100)
  if (faltante > 0) {
    return {
      valido: false,
      envio: zona.costo,
      faltante,
      mensaje: `La compra mínima para ${zona.nombre} es de ${pesos(zona.minimoCompra)}. Te faltan ${pesos(faltante)}.`,
    }
  }
  return { valido: true, envio: zona.costo, faltante: 0, mensaje: null }
}

/** Paso 2: nombre, teléfono a 10 dígitos, correo opcional y nota corta. */
export function validarContacto(d: DatosContacto): Errores<DatosContacto> {
  const e: Errores<DatosContacto> = {}
  const nombre = d.nombre.trim()
  if (!nombre) e.nombre = 'Escribe tu nombre.'
  else if (nombre.length > NOMBRE_MAXIMO) e.nombre = `El nombre admite hasta ${NOMBRE_MAXIMO} caracteres.`
  const tel = soloDigitos(d.telefono)
  if (!tel) e.telefono = 'Escribe tu teléfono.'
  else if (tel.length !== 10) e.telefono = `El teléfono debe tener 10 dígitos (llevas ${tel.length}).`
  const correo = d.correo.trim()
  if (correo && !CORREO.test(correo)) e.correo = 'Revisa el correo; por ejemplo, nombre@correo.com.'
  if (d.notas.trim().length > NOTAS_MAXIMO) e.notas = `La nota admite hasta ${NOTAS_MAXIMO} caracteres.`
  return e
}

/** Dirección, solo para entrega a domicilio: CP de 5 dígitos que llena colonia, municipio y estado. */
export function validarDireccion(d: Direccion): Errores<Direccion> {
  const e: Errores<Direccion> = {}
  if (!d.calle.trim()) e.calle = 'Escribe la calle.'
  if (!d.numero.trim()) e.numero = 'Escribe el número exterior.'
  if (!/^\d{5}$/.test(d.codigoPostal.trim())) e.codigoPostal = 'El código postal tiene 5 dígitos.'
  else if (!d.colonia.trim()) e.colonia = 'Elige tu colonia.'
  return e
}

export const sinErrores = (e: object) => Object.keys(e).length === 0

/** Dirección tal como se guarda en pedido.direccion_entrega (jsonb). */
export function direccionParaPedido(d: Direccion) {
  return {
    calle: d.calle.trim(),
    numero: d.numero.trim(),
    interior: d.interior.trim() || null,
    codigoPostal: d.codigoPostal.trim(),
    colonia: d.colonia.trim(),
    municipio: d.municipio.trim(),
    estado: d.estado.trim(),
    referencias: d.referencias.trim() || null,
  }
}
