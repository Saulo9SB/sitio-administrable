import { computed, ref } from 'vue'

import { ApiError } from './http'

/**
 * Estado de errores de un formulario (ADM-002): errores junto a cada campo y un resumen arriba.
 * `capturar` interpreta un {@link ApiError}: los 400 van por campo; los demás, al mensaje general.
 */
export function useErroresFormulario() {
  const campos = ref<Record<string, string[]>>({})
  const general = ref('')
  const reintentar = ref<(() => Promise<unknown>) | undefined>()

  const resumen = computed(() =>
    Object.entries(campos.value).flatMap(([campo, mensajes]) =>
      mensajes.map((m) => ({ campo, mensaje: m })),
    ),
  )
  const hayErrores = computed(() => resumen.value.length > 0 || general.value !== '')

  function limpiar() {
    campos.value = {}
    general.value = ''
    reintentar.value = undefined
  }

  /** Primer mensaje del campo (para mostrar debajo del input). */
  function de(campo: string): string | undefined {
    return campos.value[campo]?.[0]
  }

  function fijar(campo: string, mensaje: string) {
    campos.value = { ...campos.value, [campo]: [mensaje] }
  }

  /** Devuelve `true` si el error se mostró en el formulario; los que no son de la API se relanzan. */
  function capturar(error: unknown): true {
    if (!(error instanceof ApiError)) throw error
    if (error.tipo === 'validacion' && Object.keys(error.campos).length > 0) {
      campos.value = error.campos
      general.value = ''
    } else {
      general.value = error.message
    }
    reintentar.value = error.reintentar
    return true
  }

  return { campos, general, resumen, hayErrores, reintentar, limpiar, de, fijar, capturar }
}
