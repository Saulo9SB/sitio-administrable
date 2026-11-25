<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import { Minus, Plus } from 'lucide-vue-next'
import {
  formatearCantidad,
  maximoValido,
  normalizarCantidad,
  parsearCantidad,
  pasoCantidad,
  type ReglaUnidad,
} from '../utils/cantidad'

/**
 * Selector de cantidad (PUB-021): botones − / + de 44 px y campo editable. La unidad decide
 * mínimo, incremento y decimales; nunca supera el disponible ni 999. Si el cliente escribe
 * una cantidad inválida se corrige al valor válido más cercano y se le dice por qué.
 */
const props = defineProps<{
  regla: ReglaUnidad
  disponible: number
  /** Etiqueta visible del grupo, p. ej. "Cantidad". */
  etiqueta: string
}>()

const cantidad = defineModel<number>({ required: true })

const id = useId()
const texto = ref(formatearCantidad(cantidad.value, props.regla))
const mensaje = ref('')

const max = computed(() => maximoValido(props.regla, props.disponible))
const sinExistencias = computed(() => max.value === null)
const inc = computed(() => formatearCantidad(props.regla.incremento, props.regla))
const conDecimales = computed(() => props.regla.decimales > 0)
const ayuda = computed(() =>
  conDecimales.value || props.regla.incremento !== 1 || props.regla.minimo !== 1
    ? `Desde ${formatearCantidad(props.regla.minimo, props.regla)} ${props.regla.unidad}, de ${inc.value} en ${inc.value}.`
    : '',
)

watch(cantidad, (v) => {
  texto.value = formatearCantidad(v, props.regla)
})

function fijar(valor: number | null, aviso: string | null = null) {
  mensaje.value = aviso ?? ''
  if (valor === null) return
  cantidad.value = valor
  texto.value = formatearCantidad(valor, props.regla)
}

function paso(direccion: 1 | -1) {
  fijar(pasoCantidad(cantidad.value, direccion, props.regla, props.disponible))
}

function confirmar() {
  // Enter y luego salir del campo disparan dos confirmaciones: la segunda ve el texto ya
  // corregido y no debe borrar el aviso que el cliente aún no lee.
  if (texto.value === formatearCantidad(cantidad.value, props.regla)) return
  const leido = parsearCantidad(texto.value)
  if (leido === null) {
    fijar(cantidad.value, `Escribe una cantidad, por ejemplo ${formatearCantidad(props.regla.minimo, props.regla)}.`)
    return
  }
  const r = normalizarCantidad(leido, props.regla, props.disponible)
  fijar(r.valor, r.mensaje)
}
</script>

<template>
  <div class="selector" role="group" :aria-labelledby="`${id}-etiqueta`">
    <span :id="`${id}-etiqueta`" class="selector__etiqueta">{{ etiqueta }}</span>
    <div class="selector__fila">
      <button
        type="button"
        class="selector__boton"
        :aria-label="`Quitar ${inc} ${regla.unidad}`"
        :disabled="sinExistencias || cantidad <= regla.minimo"
        @click="paso(-1)"
      >
        <Minus aria-hidden="true" :size="20" />
      </button>
      <input
        :id="`${id}-campo`"
        v-model="texto"
        class="selector__campo"
        type="text"
        :inputmode="conDecimales ? 'decimal' : 'numeric'"
        autocomplete="off"
        :aria-label="`${etiqueta} en ${regla.unidad}`"
        :aria-describedby="[ayuda ? `${id}-ayuda` : '', `${id}-mensaje`].filter(Boolean).join(' ')"
        :disabled="sinExistencias"
        @change="confirmar"
        @keydown.enter.prevent="confirmar"
      >
      <button
        type="button"
        class="selector__boton"
        :aria-label="`Agregar ${inc} ${regla.unidad}`"
        :disabled="sinExistencias || (max !== null && cantidad >= max)"
        @click="paso(1)"
      >
        <Plus aria-hidden="true" :size="20" />
      </button>
      <span class="selector__unidad" aria-hidden="true">{{ regla.unidad }}</span>
    </div>
    <p v-if="ayuda" :id="`${id}-ayuda`" class="selector__ayuda">{{ ayuda }}</p>
    <p :id="`${id}-mensaje`" class="selector__mensaje" aria-live="polite" data-testid="mensaje-cantidad">{{ mensaje }}</p>
  </div>
</template>

<style scoped>
.selector {
  display: flex;
  flex-direction: column;
  gap: var(--space-1);
}
.selector__etiqueta {
  font: var(--text-label);
}
.selector__fila {
  display: flex;
  align-items: center;
  gap: var(--space-2);
}
.selector__boton {
  display: inline-grid;
  place-items: center;
  width: var(--size-touch);
  height: var(--size-touch);
  border: 1px solid var(--border-strong);
  border-radius: var(--radius-md);
  background: var(--surface);
  color: var(--text);
  cursor: pointer;
}
.selector__boton:hover:not(:disabled) {
  background: var(--surface-sunken);
}
.selector__boton:disabled {
  color: var(--text-muted);
  background: var(--surface-sunken);
  cursor: not-allowed;
}
.selector__campo {
  width: 5.5rem;
  min-height: var(--size-control);
  padding: 0 var(--space-2);
  border: 1px solid var(--border-strong);
  border-radius: var(--radius-md);
  background: var(--surface);
  color: var(--text);
  font: var(--text-body);
  text-align: center;
  font-variant-numeric: tabular-nums;
}
.selector__unidad,
.selector__ayuda {
  color: var(--text-muted);
}
.selector__ayuda,
.selector__mensaje {
  margin: 0;
  font: var(--text-body-sm);
}
.selector__mensaje {
  color: var(--warning-text);
  min-height: 1.25rem;
}
</style>
