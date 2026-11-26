import { nextTick, ref, type Ref } from 'vue'

/**
 * ADM-015/017: ordenar una lista arrastrando o con los botones subir/bajar. El cambio se ve al
 * instante y se guarda con la lista completa; si la API lo rechaza, la lista vuelve al orden
 * anterior. Tras mover con un botón, el foco sigue al elemento movido y un aviso `aria-live`
 * dice su nueva posición.
 *
 * Los botones deben llevar `data-orden-id` (id del elemento) y `data-orden` (`subir` | `bajar`)
 * dentro de `contenedor`.
 */
export function useOrdenable<T>(opciones: {
  lista: Ref<T[]>
  id: (item: T) => string
  nombre: (item: T) => string
  /** Guarda el orden nuevo (puede reemplazar `lista` con la respuesta); si lanza, se revierte. */
  guardar: (nueva: T[]) => Promise<void>
  alFallar: (error: unknown) => void
  contenedor: Ref<HTMLElement | undefined>
}) {
  const { lista, id, nombre, guardar, alFallar, contenedor } = opciones
  const anuncio = ref('')
  const arrastrado = ref<number>()
  const destino = ref<number>()

  async function aplicar(nueva: T[], movido: T) {
    const anterior = lista.value
    lista.value = nueva
    anuncio.value = `${nombre(movido)} quedó en la posición ${nueva.indexOf(movido) + 1} de ${nueva.length}.`
    try {
      await guardar(nueva)
    } catch (e) {
      lista.value = anterior
      anuncio.value = `No se guardó el orden; ${nombre(movido)} volvió a su lugar.`
      alFallar(e)
    }
  }

  async function enfocar(item: T, preferido: 'subir' | 'bajar') {
    await nextTick()
    const boton = (dir: string) =>
      contenedor.value?.querySelector<HTMLButtonElement>(
        `[data-orden-id="${id(item)}"][data-orden="${dir}"]`,
      )
    const primero = boton(preferido)
    const otro = boton(preferido === 'subir' ? 'bajar' : 'subir')
    ;(primero && !primero.disabled ? primero : otro)?.focus()
  }

  function mover(indice: number, delta: -1 | 1) {
    const destinoIndice = indice + delta
    if (destinoIndice < 0 || destinoIndice >= lista.value.length) return
    const copia = [...lista.value]
    const movido = copia[indice]!
    ;[copia[indice], copia[destinoIndice]] = [copia[destinoIndice]!, movido]
    const guardado = aplicar(copia, movido)
    void enfocar(movido, delta < 0 ? 'subir' : 'bajar')
    return guardado
  }

  function alIniciar(indice: number, e: DragEvent) {
    arrastrado.value = indice
    const item = lista.value[indice]
    if (e.dataTransfer && item) {
      e.dataTransfer.effectAllowed = 'move'
      // Firefox no inicia el arrastre sin datos.
      e.dataTransfer.setData('text/plain', id(item))
    }
  }

  function alPasar(indice: number, e: DragEvent) {
    if (arrastrado.value === undefined) return
    e.preventDefault()
    if (e.dataTransfer) e.dataTransfer.dropEffect = 'move'
    destino.value = indice
  }

  function alSoltar(indice: number) {
    const desde = arrastrado.value
    alTerminar()
    if (desde === undefined || desde === indice) return
    const copia = [...lista.value]
    const [movido] = copia.splice(desde, 1)
    if (!movido) return
    copia.splice(indice, 0, movido)
    return aplicar(copia, movido)
  }

  function alTerminar() {
    arrastrado.value = undefined
    destino.value = undefined
  }

  return { anuncio, arrastrado, destino, mover, alIniciar, alPasar, alSoltar, alTerminar }
}
