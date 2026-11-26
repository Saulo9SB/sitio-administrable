<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'

import { api, ApiError } from '@/api/http'

/**
 * ADM-011: domicilio a partir del código postal (doc 05 §2, D-36). Al completar los 5 dígitos se
 * consulta el catálogo (API-008) y se llenan estado y municipio; la colonia se elige de las del CP
 * o, con "Otra…", se escribe a mano. Un CP que no está en el catálogo muestra "C.P. no encontrado".
 */
export interface Domicilio {
  codigoPostal: string
  colonia: string
  ciudad: string
  estado: string
}

interface RespuestaCp {
  cp: string
  municipio: string
  estado: string
  ciudad: string | null
  colonias: { asentamiento: string; tipo: string }[]
}

const OTRA = '__otra__'

const props = defineProps<{ idPrefijo?: string }>()
const modelo = defineModel<Domicilio>({ required: true })

const colonias = ref<string[]>([])
const eleccion = ref<string | null>(null)
const mensaje = ref('')
const buscando = ref(false)
const id = (campo: string) => `${props.idPrefijo ?? 'domicilio'}-${campo}`

const opciones = computed(() => [
  ...colonias.value.map((c) => ({ label: c, value: c })),
  { label: 'Otra…', value: OTRA },
])
const libre = computed(() => eleccion.value === OTRA)

function fijar(cambios: Partial<Domicilio>) {
  modelo.value = { ...modelo.value, ...cambios }
}

async function buscar(cp: string) {
  buscando.value = true
  mensaje.value = ''
  try {
    const r = await api<RespuestaCp>(`/catalogos/cp/${cp}`)
    colonias.value = r.colonias.map((c) => c.asentamiento)
    const actual = modelo.value.colonia
    eleccion.value = actual ? (colonias.value.includes(actual) ? actual : OTRA) : null
    fijar({ estado: r.estado, ciudad: r.municipio })
  } catch (e) {
    colonias.value = []
    eleccion.value = null
    mensaje.value =
      e instanceof ApiError && e.status === 404
        ? 'C.P. no encontrado. Revisa los 5 dígitos.'
        : 'No se pudo consultar el código postal. Intenta de nuevo.'
  } finally {
    buscando.value = false
  }
}

function alEscribirCp(valor: string | undefined) {
  const cp = (valor ?? '').replace(/\D/g, '').slice(0, 5)
  fijar({ codigoPostal: cp })
  if (cp.length === 5) void buscar(cp)
  else {
    colonias.value = []
    mensaje.value = ''
  }
}

function alElegir(valor: string | null) {
  eleccion.value = valor
  fijar({ colonia: valor && valor !== OTRA ? valor : '' })
}

// Al abrir un registro existente, cargar sus colonias.
watch(
  () => modelo.value.codigoPostal,
  (cp, anterior) => {
    if (anterior === undefined && cp?.length === 5) void buscar(cp)
  },
  { immediate: true },
)
</script>

<template>
  <div class="domicilio">
    <label :for="id('cp')">C.P.</label>
    <InputText
      :id="id('cp')"
      :model-value="modelo.codigoPostal"
      inputmode="numeric"
      maxlength="5"
      :invalid="!!mensaje"
      data-testid="cp"
      @update:model-value="alEscribirCp"
    />
    <small v-if="buscando" class="texto-secundario">Buscando…</small>
    <small v-if="mensaje" class="campo__error" role="alert" data-testid="cp-error">{{
      mensaje
    }}</small>

    <label :for="id('colonia')">Colonia</label>
    <Select
      :input-id="id('colonia')"
      :model-value="eleccion"
      :options="opciones"
      option-label="label"
      option-value="value"
      :disabled="colonias.length === 0"
      placeholder="Elige la colonia"
      data-testid="colonia"
      @update:model-value="alElegir"
    />
    <InputText
      v-if="libre"
      :id="id('colonia-otra')"
      :model-value="modelo.colonia"
      maxlength="200"
      aria-label="Escribe la colonia"
      data-testid="colonia-otra"
      @update:model-value="(v) => fijar({ colonia: v ?? '' })"
    />

    <label :for="id('ciudad')">Ciudad o municipio</label>
    <InputText
      :id="id('ciudad')"
      :model-value="modelo.ciudad"
      maxlength="120"
      @update:model-value="(v) => fijar({ ciudad: v ?? '' })"
    />
    <label :for="id('estado')">Estado</label>
    <InputText
      :id="id('estado')"
      :model-value="modelo.estado"
      maxlength="60"
      @update:model-value="(v) => fijar({ estado: v ?? '' })"
    />
  </div>
</template>

<style scoped>
.domicilio {
  display: grid;
  gap: 0.5rem;
}
.campo__error {
  color: var(--p-red-600, #b3261e);
}
</style>
