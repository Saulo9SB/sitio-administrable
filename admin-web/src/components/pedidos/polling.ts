import { onBeforeUnmount, onMounted, ref } from 'vue'

import { api } from '@/api/http'

/**
 * ADM-031: revisa GET /api/admin/orders/changes (API-051) cada 30 s mientras la pestaña está
 * visible. Un pedido nuevo o recién pagado se resalta y, si la persona lo activó, suena un aviso.
 * Un error de red no detiene la revisión: se reintenta con espera creciente (hasta 5 min).
 */
export const INTERVALO_MS = 30_000
export const ESPERA_MAXIMA_MS = 5 * 60_000
const CLAVE_SONIDO = 'admin.pedidos.sonido'
const PAGADOS = ['pagado', 'pagado_tras_vencimiento']

export interface CambioPedido {
  id: string
  estadoPago: string
}

/** Espera antes de la siguiente revisión: 30 s, y con fallos 60 s, 120 s… hasta 5 min. */
export function siguienteEspera(fallosSeguidos: number): number {
  if (fallosSeguidos <= 0) return INTERVALO_MS
  return Math.min(INTERVALO_MS * 2 ** fallosSeguidos, ESPERA_MAXIMA_MS)
}

/**
 * Qué pedidos avisar: los que no se conocían (nuevos) y los que pasaron a pagado. Actualiza
 * `conocidos` con el último estado de pago de cada uno.
 */
export function pedidosParaAvisar(
  conocidos: Map<string, string>,
  cambios: CambioPedido[],
): string[] {
  const avisar: string[] = []
  for (const c of cambios) {
    const previo = conocidos.get(c.id)
    const nuevo = previo === undefined
    const recienPagado =
      previo !== undefined && !PAGADOS.includes(previo) && PAGADOS.includes(c.estadoPago)
    if (nuevo || recienPagado) avisar.push(c.id)
    conocidos.set(c.id, c.estadoPago)
  }
  return avisar
}

const leerSonido = () => {
  try {
    return localStorage.getItem(CLAVE_SONIDO) === '1'
  } catch {
    return false
  }
}

/** Dos tonos cortos con Web Audio; sin archivo de sonido que cargar. */
function sonar() {
  try {
    const ctx = new AudioContext()
    ;[0, 0.18].forEach((inicio, i) => {
      const osc = ctx.createOscillator()
      const vol = ctx.createGain()
      osc.frequency.value = i === 0 ? 880 : 1175
      vol.gain.setValueAtTime(0.15, ctx.currentTime + inicio)
      vol.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + inicio + 0.15)
      osc.connect(vol).connect(ctx.destination)
      osc.start(ctx.currentTime + inicio)
      osc.stop(ctx.currentTime + inicio + 0.16)
    })
  } catch {
    // Sin audio (navegador sin permiso o sin soporte): el resaltado visual basta.
  }
}

export function usePollingPedidos(alAvisar: (ids: string[]) => void) {
  const sonido = ref(leerSonido())
  const fallos = ref(0)
  const conocidos = new Map<string, string>()
  let marca = new Date().toISOString()
  let temporizador: ReturnType<typeof setTimeout> | undefined
  let activo = false

  function programar(ms: number) {
    clearTimeout(temporizador)
    if (activo && document.visibilityState === 'visible') temporizador = setTimeout(revisar, ms)
  }

  async function revisar() {
    try {
      const r = await api<{ items: CambioPedido[]; marca: string }>(
        `/orders/changes?since=${encodeURIComponent(marca)}`,
      )
      marca = r.marca
      fallos.value = 0
      const avisar = pedidosParaAvisar(conocidos, r.items)
      if (avisar.length) {
        alAvisar(avisar)
        if (sonido.value) sonar()
      }
    } catch {
      fallos.value++
    }
    programar(siguienteEspera(fallos.value))
  }

  /** Pedidos ya mostrados: no se avisan como nuevos. */
  function conocer(pedidos: CambioPedido[]) {
    for (const p of pedidos) if (!conocidos.has(p.id)) conocidos.set(p.id, p.estadoPago)
  }

  function alCambiarVisibilidad() {
    if (document.visibilityState === 'visible') void revisar()
    else clearTimeout(temporizador)
  }

  function alternarSonido() {
    sonido.value = !sonido.value
    try {
      localStorage.setItem(CLAVE_SONIDO, sonido.value ? '1' : '0')
    } catch {
      // Sin almacenamiento: la preferencia dura lo que la pestaña.
    }
    if (sonido.value) sonar()
  }

  onMounted(() => {
    activo = true
    document.addEventListener('visibilitychange', alCambiarVisibilidad)
    programar(INTERVALO_MS)
  })
  onBeforeUnmount(() => {
    activo = false
    clearTimeout(temporizador)
    document.removeEventListener('visibilitychange', alCambiarVisibilidad)
  })

  return { sonido, fallos, alternarSonido, conocer, revisar }
}
