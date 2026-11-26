/** Configuración pública de la tienda (abierta/cerrada, umbral, métodos de pago), de /api/store. */
export interface TiendaPublica {
  abierta: boolean
  mensajeCerrada: string | null
  umbralPocasExistencias: number
  whatsappPedidos: string | null
  metodosPago: { clave: string; nombre: string; vencimientoMinutos: number | null }[]
}

/** PUB-017: una sola petición compartida; si falla, se asume abierta y sin avisos. */
export function useTienda() {
  return useFetch<TiendaPublica | null>('/api/store', { key: 'tienda', default: () => null })
}
