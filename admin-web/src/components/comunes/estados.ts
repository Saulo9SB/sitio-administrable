/**
 * Diccionario único de estados (sistema de diseño, componente StatusBadge): cada estado es
 * un tono + un icono + un texto fijo. Ningún estado se comunica solo con color.
 *
 * Solo dos tonos "gritan": `nuevo` (relleno de acento: pide atender) y `accion` (borde de
 * acento: pide decidir). El resto es informativo.
 */
export type TonoEstado =
  'neutral' | 'success' | 'warning' | 'danger' | 'info' | 'primary' | 'accion' | 'nuevo'

export interface DefEstado {
  texto: string
  tono: TonoEstado
  /** Clase de PrimeIcons, sin el prefijo `pi`. */
  icono: string
}

export const ESTADOS = {
  pago: {
    pendiente: { texto: 'Pendiente', tono: 'warning', icono: 'pi-clock' },
    pagado: { texto: 'Pagado', tono: 'success', icono: 'pi-check-circle' },
    vencido: { texto: 'Vencido', tono: 'neutral', icono: 'pi-calendar-times' },
    pagado_tras_vencimiento: {
      texto: 'Pagado tras vencimiento',
      tono: 'accion',
      icono: 'pi-exclamation-triangle',
    },
    reembolsado: { texto: 'Reembolsado', tono: 'info', icono: 'pi-replay' },
  },
  entrega: {
    nuevo: { texto: 'Nuevo', tono: 'nuevo', icono: 'pi-bell' },
    en_preparacion: { texto: 'En preparación', tono: 'warning', icono: 'pi-box' },
    listo_para_recoger: { texto: 'Listo para recoger', tono: 'info', icono: 'pi-shopping-bag' },
    en_camino: { texto: 'En camino', tono: 'primary', icono: 'pi-truck' },
    entregado: { texto: 'Entregado', tono: 'success', icono: 'pi-check' },
    cancelado: { texto: 'Cancelado', tono: 'danger', icono: 'pi-times-circle' },
  },
  producto: {
    borrador: { texto: 'Borrador', tono: 'neutral', icono: 'pi-pencil' },
    publicado: { texto: 'Publicado', tono: 'success', icono: 'pi-eye' },
    inactivo: { texto: 'Inactivo', tono: 'neutral', icono: 'pi-eye-slash' },
    agotado: { texto: 'Agotado', tono: 'danger', icono: 'pi-times' },
    pocas_existencias: {
      texto: 'Pocas existencias',
      tono: 'warning',
      icono: 'pi-exclamation-triangle',
    },
  },
  tienda: {
    abierta: { texto: 'Abierta', tono: 'success', icono: 'pi-shop' },
    cerrada: { texto: 'Cerrada', tono: 'neutral', icono: 'pi-lock' },
  },
  cliente: {
    datos_por_revisar: {
      texto: 'Datos por revisar',
      tono: 'warning',
      icono: 'pi-exclamation-triangle',
    },
    contacto_pendiente: { texto: 'Contacto pendiente', tono: 'info', icono: 'pi-clock' },
    generico: { texto: 'Genérico', tono: 'neutral', icono: 'pi-lock' },
  },
  usuario: {
    activo: { texto: 'Activo', tono: 'success', icono: 'pi-check-circle' },
    inactivo: { texto: 'Inactivo', tono: 'neutral', icono: 'pi-eye-slash' },
  },
} as const satisfies Record<string, Record<string, DefEstado>>

export type TipoEstado = keyof typeof ESTADOS
export type ClaveEstado<T extends TipoEstado> = keyof (typeof ESTADOS)[T]

const DESCONOCIDO: DefEstado = {
  texto: 'Desconocido',
  tono: 'neutral',
  icono: 'pi-question-circle',
}

/** Definición de un estado; si la clave no existe (dato inesperado del servidor) devuelve "Desconocido". */
export function estadoDe(tipo: TipoEstado, clave: string): DefEstado {
  const grupo: Record<string, DefEstado> = ESTADOS[tipo]
  return grupo[clave] ?? DESCONOCIDO
}
