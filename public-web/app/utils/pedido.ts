import { formatearPrecio } from './catalogo'

/** PUB-033: lo que responde GET /api/orders/{token} (server/utils/pedido.ts). */
export interface PedidoSeguimiento {
  folio: string
  creadoAt: string
  clienteNombre: string
  lineas: { nombre: string; sku: string; unidad: string; precio: number; cantidad: number; subtotal: number }[]
  subtotal: number
  envio: number
  total: number
  tipoEntrega: string
  metodoPago: string
  estadoPago: string
  estadoEntrega: string
  expiraAt: string | null
  pagadoAt: string | null
  instrucciones: {
    sucursal?: { nombre?: string; direccion?: string; horario?: string; telefono?: string; mapaUrl?: string }
    zona?: string
    direccion?: { colonia?: string; cp?: string }
    spei?: { banco?: string; titular?: string; clabe?: string }
  }
}

export const ESTADOS_PAGO: Record<string, string> = {
  pendiente: 'Pendiente de pago',
  pagado: 'Pagado',
  pagado_tras_vencimiento: 'Pagado',
  vencido: 'Vencido',
  reembolsado: 'Reembolsado',
}

export const ESTADOS_ENTREGA: Record<string, string> = {
  nuevo: 'Recibido',
  en_preparacion: 'En preparación',
  listo_para_recoger: 'Listo para recoger',
  en_camino: 'En camino',
  entregado: 'Entregado',
  cancelado: 'Cancelado',
}

export const METODOS_PAGO: Record<string, string> = {
  efectivo_mostrador: 'Efectivo en mostrador',
  efectivo_domicilio: 'Efectivo al recibir',
  spei: 'Transferencia SPEI',
  tarjeta: 'Tarjeta',
}

export const etiquetaEstado = (mapa: Record<string, string>, clave: string) => mapa[clave] ?? clave.replaceAll('_', ' ')

const fechaHora = new Intl.DateTimeFormat('es-MX', { dateStyle: 'long', timeStyle: 'short', timeZone: 'America/Mexico_City' })

/** Fecha y hora del negocio (centro de México), igual en el servidor y en el navegador. */
export const formatearFechaHora = (iso: string) => fechaHora.format(new Date(iso))

/** ¿Hay instrucciones de pago que mostrar? Solo mientras el pedido está pendiente y no cancelado. */
export const esperaPago = (p: Pick<PedidoSeguimiento, 'estadoPago' | 'estadoEntrega'>) =>
  p.estadoPago === 'pendiente' && p.estadoEntrega !== 'cancelado'

/** CLABE en grupos de 3-3-11-1 para leerla y dictarla sin errores. */
export function formatearClabe(clabe: string): string {
  return /^\d{18}$/.test(clabe) ? `${clabe.slice(0, 3)} ${clabe.slice(3, 6)} ${clabe.slice(6, 17)} ${clabe.slice(17)}` : clabe
}

/** Mensaje prellenado para WhatsApp con folio, nombre y total (PUB-033). */
export function mensajeWhatsapp(p: Pick<PedidoSeguimiento, 'folio' | 'clienteNombre' | 'total'>): string {
  return `Hola, soy ${p.clienteNombre}. Tengo una pregunta sobre mi pedido ${p.folio} por ${formatearPrecio(p.total)}.`
}
