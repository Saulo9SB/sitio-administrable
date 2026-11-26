<script setup lang="ts">
import { ref } from 'vue'
import AutoComplete, { type AutoCompleteCompleteEvent } from 'primevue/autocomplete'

import { api } from '@/api/http'

/**
 * ADM-011: búsqueda en los catálogos del SAT (clave de producto o servicio, o clave de unidad).
 * Busca desde 2 caracteres, con espera de 300 ms entre teclas, por clave o descripción sin acentos
 * (API-008, máximo 20). El valor es la opción elegida o null.
 */
export interface OpcionSat {
  clave: string
  descripcion: string
}

const props = defineProps<{
  catalogo: 'prod-serv' | 'unidades'
  inputId?: string
  invalid?: boolean
  placeholder?: string
}>()
const modelo = defineModel<OpcionSat | null>({ default: null })

const sugerencias = ref<OpcionSat[]>([])
const error = ref('')

async function buscar(e: AutoCompleteCompleteEvent) {
  error.value = ''
  try {
    sugerencias.value = await api<OpcionSat[]>(
      `/catalogos/sat/${props.catalogo}?q=${encodeURIComponent(e.query)}`,
    )
  } catch {
    sugerencias.value = []
    error.value = 'No se pudo buscar en el catálogo. Intenta de nuevo.'
  }
}

const etiqueta = (o: OpcionSat) => `${o.clave} — ${o.descripcion}`
</script>

<template>
  <div class="buscador-sat">
    <AutoComplete
      v-model="modelo"
      :suggestions="sugerencias"
      :option-label="etiqueta"
      :delay="300"
      :min-length="2"
      :input-id="inputId"
      :invalid="invalid"
      :placeholder="placeholder ?? 'Escribe la clave o una palabra'"
      force-selection
      fluid
      data-testid="buscador-sat"
      @complete="buscar"
    >
      <template #option="{ option }">
        <strong>{{ option.clave }}</strong> {{ option.descripcion }}
      </template>
      <template #empty>Sin resultados: prueba con otra palabra.</template>
    </AutoComplete>
    <small v-if="error" class="campo__error" role="alert">{{ error }}</small>
  </div>
</template>

<style scoped>
.campo__error {
  color: var(--p-red-600, #b3261e);
}
</style>
