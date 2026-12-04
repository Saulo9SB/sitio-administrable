/**
 * ADM-033: qué acciones se ofrecen sobre un pedido según su estado y los permisos del usuario.
 * Repite las reglas del backend (MaquinaEntrega, Pedido) para no mostrar botones que
 * terminarían en 409; quien decide de verdad sigue siendo la API.
 */

export interface PedidoParaAcciones {
  tipoEntrega: string
  metodoPago: string
  estadoPago: string
  estadoEntrega: string
  reserva: string
  total: number
}

export type Accion =
  | 'pagar'
  | 'avanzar'
  | 'entregar-cobrar'
  | 'entregar-excepcion'
  | 'cancelar'
  | 'reembolsar'
  | 'pago-tardio'

export interface Permisos {
  gestionar: boolean
  marcarPagado: boolean
}

export const ETIQUETA_ENTREGA: Record<string, string> = {
  nuevo: 'Nuevo',
  en_preparacion: 'En preparación',
  listo_para_recoger: 'Listo para recoger',
  en_camino: 'En camino',
  entregado: 'Entregado',
  cancelado: 'Cancelado',
}

const FINALES = ['entregado', 'cancelado']

/** Siguiente estado de entrega (D-21): nuevo → en preparación → listo/en camino → entregado. */
export function siguienteEntrega(p: Pick<PedidoParaAcciones, 'estadoEntrega' | 'tipoEntrega'>) {
  switch (p.estadoEntrega) {
    case 'nuevo':
      return 'en_preparacion'
    case 'en_preparacion':
      return p.tipoEntrega === 'domicilio' ? 'en_camino' : 'listo_para_recoger'
    case 'listo_para_recoger':
    case 'en_camino':
      return 'entregado'
    default:
      return null
  }
}

/** ¿La venta ya está cobrada y convertida? Solo así se entrega sin excepción. */
export function ventaConvertida(p: Pick<PedidoParaAcciones, 'estadoPago' | 'reserva'>): boolean {
  return (
    p.estadoPago === 'pagado' ||
    (p.estadoPago === 'pagado_tras_vencimiento' && p.reserva === 'convertida')
  )
}

export function estaPagado(p: Pick<PedidoParaAcciones, 'estadoPago'>): boolean {
  return p.estadoPago === 'pagado' || p.estadoPago === 'pagado_tras_vencimiento'
}

/** El reembolso total solo procede con el pedido cancelado o entregado; antes, solo parcial. */
export function reembolsoTotalPermitido(p: Pick<PedidoParaAcciones, 'estadoEntrega'>): boolean {
  return FINALES.includes(p.estadoEntrega)
}

export function accionesDisponibles(p: PedidoParaAcciones, permisos: Permisos): Accion[] {
  const acciones: Accion[] = []
  const final = FINALES.includes(p.estadoEntrega)

  if (
    permisos.marcarPagado &&
    p.metodoPago !== 'tarjeta' &&
    p.estadoPago === 'pendiente' &&
    p.estadoEntrega !== 'cancelado'
  )
    acciones.push('pagar')

  const siguiente = siguienteEntrega(p)
  if (siguiente && siguiente !== 'entregado' && permisos.gestionar) acciones.push('avanzar')
  if (siguiente === 'entregado') {
    if (ventaConvertida(p)) {
      if (permisos.gestionar) acciones.push('avanzar')
    } else if (permisos.marcarPagado) {
      if (p.metodoPago === 'efectivo_domicilio' && p.estadoPago === 'pendiente')
        acciones.push('entregar-cobrar')
      else if (permisos.gestionar) acciones.push('entregar-excepcion')
    }
  }

  if (!final && permisos.gestionar) acciones.push('cancelar')
  if (p.estadoPago === 'pagado_tras_vencimiento' && permisos.marcarPagado)
    acciones.push('pago-tardio')
  else if (estaPagado(p) && permisos.marcarPagado) acciones.push('reembolsar')

  return acciones
}

/** Texto del botón que avanza la entrega. */
export function etiquetaAvanzar(p: Pick<PedidoParaAcciones, 'estadoEntrega' | 'tipoEntrega'>) {
  const s = siguienteEntrega(p)
  return s === 'entregado' ? 'Marcar entregado' : `Pasar a "${ETIQUETA_ENTREGA[s ?? ''] ?? s}"`
}
