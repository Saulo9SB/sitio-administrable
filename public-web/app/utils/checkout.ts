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
    cp: d.codigoPostal.trim(),
    colonia: d.colonia.trim(),
    municipio: d.municipio.trim(),
    estado: d.estado.trim(),
    referencias: d.referencias.trim() || null,
  }
}

export interface MetodoPagoPublico {
  clave: string
  nombre: string
  vencimientoMinutos: number | null
}

/**
 * PUB-029: métodos activos que tienen sentido para la entrega elegida. Efectivo en mostrador solo
 * al recoger; efectivo a domicilio solo con entrega a domicilio (fn_crear_pedido lo exige).
 */
export function metodosParaEntrega(metodos: MetodoPagoPublico[], tipo: TipoEntrega | null): MetodoPagoPublico[] {
  return metodos.filter((m) => {
    if (m.clave === 'efectivo_mostrador') return tipo === 'recoger'
    if (m.clave === 'efectivo_domicilio') return tipo === 'domicilio'
    return true
  })
}

/** Texto del apartado: cuánto tiempo se guarda el pedido sin pagar. */
export function textoVencimiento(minutos: number | null): string | null {
  if (minutos == null) return null
  if (minutos < 60) return `Apartamos tu pedido ${minutos} minutos mientras pagas.`
  const horas = Math.round(minutos / 6) / 10
  return `Apartamos tu pedido ${horas} ${horas === 1 ? 'hora' : 'horas'} mientras pagas.`
}

export type AccionError = 'carrito' | 'entrega' | 'datos' | 'reintentar' | 'ninguna'

/**
 * PUB-031: cada código de POST /api/orders → mensaje para el cliente y a qué paso volver.
 * El carrito nunca se pierde por un error.
 */
export function explicarErrorPedido(codigo: string | undefined, estado?: number): { mensaje: string; accion: AccionError } {
  switch (codigo) {
    case 'stock_insuficiente':
      return { mensaje: 'Ya no hay suficiente existencia de uno de tus productos. Revisa tu carrito.', accion: 'carrito' }
    case 'producto_no_disponible':
    case 'cantidad_invalida':
      return { mensaje: 'Uno de tus productos cambió o ya no está a la venta. Revisa tu carrito.', accion: 'carrito' }
    case 'tienda_cerrada':
      return { mensaje: 'La tienda en línea acaba de cerrar. Tu carrito se guarda para cuando abra.', accion: 'ninguna' }
    case 'limite_pedidos':
      return {
        mensaje: 'Recibimos varios pedidos con este teléfono en la última hora. Espera un poco o escríbenos por WhatsApp.',
        accion: 'ninguna',
      }
    case 'minimo_no_alcanzado':
    case 'zona_invalida':
      return { mensaje: 'Revisa la zona de entrega: el mínimo o la zona cambiaron.', accion: 'entrega' }
    case 'metodo_inactivo':
      return { mensaje: 'Ese método de pago ya no está disponible. Elige otro.', accion: 'reintentar' }
    case 'datos_invalidos':
    case 'pedido_invalido':
      return { mensaje: 'Revisa tus datos: alguno no es válido.', accion: 'datos' }
    case 'turnstile_invalido':
      return { mensaje: 'No pudimos verificar que no eres un robot. Vuelve a intentarlo.', accion: 'reintentar' }
    case 'sucursal_inactiva':
      return { mensaje: 'La sucursal ya no recibe pedidos en línea. Elige otra sucursal.', accion: 'carrito' }
    default:
      return {
        mensaje: estado === 503 || !estado
          ? 'No pudimos registrar tu pedido por un problema de conexión. Tu carrito sigue guardado; intenta de nuevo.'
          : 'No pudimos registrar tu pedido. Intenta de nuevo.',
        accion: 'reintentar',
      }
  }
}

// PUB-028: "Necesito factura".

export interface DatosFactura {
  rfc: string
  razonSocial: string
  regimenFiscal: string
  usoCfdi: string
  codigoPostal: string
  correo: string
}

export interface OpcionSat {
  clave: string
  descripcion: string
  fisica: boolean
  moral: boolean
}

/** Mismo patrón que fn_crear_pedido: 3 letras + fecha + homoclave (moral) o 4 letras (física). */
const RFC = /^[A-ZÑ&]{3,4}[0-9]{6}[A-Z0-9]{3}$/
const RFC_GENERICOS = ['XAXX010101000', 'XEXX010101000']

export const normalizarRfc = (rfc: string) => rfc.toUpperCase().replace(/[^A-ZÑ&0-9]/g, '')

/** 12 caracteres = persona moral; 13 = física. Sin RFC válido no se sabe. */
export function tipoPersonaDeRfc(rfc: string): 'fisica' | 'moral' | null {
  const r = normalizarRfc(rfc)
  if (!RFC.test(r)) return null
  return r.length === 12 ? 'moral' : 'fisica'
}

/** Regímenes que aplican al tipo de persona del RFC (todos mientras no haya RFC válido). */
export function filtrarPorPersona<T extends OpcionSat>(opciones: T[], tipo: 'fisica' | 'moral' | null): T[] {
  if (!tipo) return opciones
  return opciones.filter((o) => (tipo === 'moral' ? o.moral : o.fisica))
}

export function validarFactura(d: DatosFactura): Errores<DatosFactura> {
  const e: Errores<DatosFactura> = {}
  const rfc = normalizarRfc(d.rfc)
  if (!rfc) e.rfc = 'Escribe el RFC.'
  else if (RFC_GENERICOS.includes(rfc)) e.rfc = 'Ese es el RFC genérico; para facturar necesitamos el tuyo.'
  else if (!RFC.test(rfc)) e.rfc = 'El RFC no es válido: 12 caracteres (empresa) o 13 (persona física).'
  if (!d.razonSocial.trim()) e.razonSocial = 'Escribe el nombre o razón social como aparece en tu constancia.'
  if (!d.regimenFiscal) e.regimenFiscal = 'Elige el régimen fiscal.'
  if (!d.usoCfdi) e.usoCfdi = 'Elige el uso del CFDI.'
  if (!/^\d{5}$/.test(d.codigoPostal.trim())) e.codigoPostal = 'El código postal fiscal tiene 5 dígitos.'
  const correo = d.correo.trim()
  if (!correo) e.correo = 'Escribe el correo donde recibirás la factura.'
  else if (!CORREO.test(correo)) e.correo = 'Revisa el correo; por ejemplo, nombre@correo.com.'
  return e
}

/** Datos fiscales tal como los recibe fn_crear_pedido (datosFactura). */
export function facturaParaPedido(d: DatosFactura) {
  return {
    rfc: normalizarRfc(d.rfc),
    razonSocial: d.razonSocial.trim().toUpperCase(),
    regimenFiscal: d.regimenFiscal,
    usoCfdi: d.usoCfdi,
    codigoPostal: d.codigoPostal.trim(),
    correo: d.correo.trim(),
  }
}
