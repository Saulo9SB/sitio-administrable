<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import RadioButton from 'primevue/radiobutton'
import ToggleSwitch from 'primevue/toggleswitch'

import { ApiError, api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import {
  dominioCoincide,
  iconoRed,
  LABEL_MAX,
  mensajeDominio,
  NOMBRES_RED,
  REDES,
  URL_MAX,
  type Red,
  type RedSocialApi,
} from './redes'

/**
 * ADM-018: alta y edición de una red social del footer (API-027). Alta con POST
 * /footer/social-links (red, URL, etiqueta solo para "otra", visible); edición con PUT
 * /footer/social-links/{id} (la red no cambia). Si la URL no es del dominio de la red se advierte
 * mientras se escribe, sin impedir guardar (RN-21). Un 409 `red_duplicada` va junto a la red; un
 * 409 `limite_redes` se reenvía a la lista.
 */
const props = defineProps<{
  /** Red por editar; sin ella es un alta. */
  editando?: RedSocialApi
  /** Redes que ya están en el footer (solo "otra" se repite). */
  usadas: ReadonlySet<string>
}>()

const visible = defineModel<boolean>('visible', { required: true })
const emit = defineEmits<{
  guardada: [red: RedSocialApi]
  /** Error que no es de un campo (p. ej. `limite_redes`): lo muestra la lista. */
  fallo: [error: unknown]
}>()

// En el script: un "//" literal en un atributo del template confunde a vue-tsc.
const EJEMPLO_URL = 'https://'

const red = ref<Red>('facebook')
const url = ref('')
const label = ref('')
const mostrar = ref(true)
const guardando = ref(false)
const form = useErroresFormulario()

watch(visible, (abierto) => {
  if (!abierto) return
  const e = props.editando
  red.value = (e?.network as Red) ?? REDES.find((r) => !props.usadas.has(r)) ?? 'otra'
  url.value = e?.url ?? ''
  label.value = e?.label ?? ''
  mostrar.value = e?.isVisible ?? true
  form.limpiar()
})

function esHttps(valor: string): boolean {
  try {
    return new URL(valor).protocol === 'https:'
  } catch {
    return false
  }
}

const advertenciaDominio = computed(() => {
  const u = url.value.trim()
  return u && esHttps(u) && !dominioCoincide(red.value, u) ? mensajeDominio(red.value) : ''
})

/** Mismas reglas y mensajes que CrearRedSocialValidator / EditarRedSocialValidator. */
function validar(): boolean {
  form.limpiar()
  const u = url.value.trim()
  if (!u) form.fijar('url', 'Es obligatorio.')
  else if (u.length > URL_MAX) form.fijar('url', `Máximo ${URL_MAX} caracteres.`)
  else if (!esHttps(u)) form.fijar('url', 'Debe ser una dirección que empiece con https://.')
  if (red.value === 'otra' && !label.value.trim())
    form.fijar('label', 'La red "otra" necesita una etiqueta.')
  else if (label.value.trim().length > LABEL_MAX)
    form.fijar('label', `Máximo ${LABEL_MAX} caracteres.`)
  return !form.hayErrores.value
}

async function guardar() {
  if (!validar()) return
  guardando.value = true
  const etiqueta = red.value === 'otra' ? label.value.trim() : null
  const body = { url: url.value.trim(), label: etiqueta, isVisible: mostrar.value }
  try {
    const guardada = props.editando
      ? await api<RedSocialApi>(`/footer/social-links/${props.editando.id}`, {
          method: 'PUT',
          body,
        })
      : await api<RedSocialApi>('/footer/social-links', {
          method: 'POST',
          body: { network: red.value, ...body },
        })
    visible.value = false
    emit('guardada', guardada)
  } catch (e) {
    if (e instanceof ApiError && e.code === 'red_duplicada') form.fijar('network', e.message)
    else if (e instanceof ApiError && e.code === 'limite_redes') {
      visible.value = false
      emit('fallo', e)
    } else form.capturar(e)
  } finally {
    guardando.value = false
  }
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    modal
    :header="editando ? 'Editar red social' : 'Agregar red social'"
  >
    <form class="formulario-red" novalidate @submit.prevent="guardar">
      <ResumenErrores
        :errores="form.resumen.value"
        :general="form.general.value"
        :etiquetas="{ network: 'Red', url: 'Dirección', label: 'Etiqueta' }"
      />
      <fieldset id="campo-network" class="formulario-red__redes">
        <legend>Red</legend>
        <div
          v-for="opcion in REDES"
          :key="opcion"
          class="formulario-red__opcion"
          :data-testid="`red-${opcion}`"
        >
          <RadioButton
            v-model="red"
            :input-id="`red-${opcion}`"
            name="red"
            :value="opcion"
            :disabled="!!editando || usadas.has(opcion)"
          />
          <label :for="`red-${opcion}`">
            <i :class="iconoRed(opcion)" aria-hidden="true" /> {{ NOMBRES_RED[opcion] }}
          </label>
        </div>
        <small v-if="editando" class="texto-secundario"
          >La red no se cambia; para otra red, agrega una nueva.</small
        >
        <small v-if="form.de('network')" class="campo__error" data-testid="error-network">{{
          form.de('network')
        }}</small>
      </fieldset>

      <div v-if="red === 'otra'" class="campo">
        <label for="campo-label">Etiqueta</label>
        <InputText
          id="campo-label"
          v-model="label"
          :maxlength="LABEL_MAX"
          :invalid="!!form.de('label')"
          data-testid="campo-label"
        />
        <small v-if="form.de('label')" class="campo__error" data-testid="error-label">{{
          form.de('label')
        }}</small>
      </div>

      <div class="campo">
        <label for="campo-url">Dirección</label>
        <InputText
          id="campo-url"
          v-model="url"
          type="url"
          :placeholder="EJEMPLO_URL"
          :maxlength="URL_MAX"
          :invalid="!!form.de('url')"
          :aria-describedby="advertenciaDominio ? 'aviso-dominio' : undefined"
          data-testid="campo-url"
        />
        <small v-if="form.de('url')" class="campo__error" data-testid="error-url">{{
          form.de('url')
        }}</small>
        <small
          v-if="advertenciaDominio"
          id="aviso-dominio"
          class="campo__aviso"
          role="status"
          data-testid="aviso-dominio"
        >
          <i class="pi pi-exclamation-triangle" aria-hidden="true" />
          {{ advertenciaDominio }}
        </small>
      </div>

      <div class="formulario-red__visible">
        <ToggleSwitch v-model="mostrar" input-id="campo-visible" data-testid="campo-visible" />
        <label for="campo-visible">Mostrar en el sitio</label>
      </div>

      <div class="formulario-red__botones">
        <Button type="button" label="Volver" severity="secondary" text @click="visible = false" />
        <Button type="submit" label="Guardar" :loading="guardando" data-testid="guardar-red" />
      </div>
    </form>
  </Dialog>
</template>

<style scoped>
.formulario-red {
  display: grid;
  gap: 1rem;
  min-width: min(28rem, 80vw);
}

.formulario-red__redes {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(8rem, 1fr));
  gap: 0.5rem;
  border: 0;
  margin: 0;
  padding: 0;
}

.formulario-red__redes legend {
  margin-bottom: 0.5rem;
}

.formulario-red__redes small {
  grid-column: 1 / -1;
}

.formulario-red__opcion,
.formulario-red__visible {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.formulario-red__botones {
  display: flex;
  justify-content: flex-end;
  gap: 0.5rem;
}

.campo {
  display: grid;
  gap: 0.25rem;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}

.campo__aviso {
  display: flex;
  gap: 0.375rem;
  align-items: baseline;
  color: var(--p-amber-800, #7a4b00);
}
</style>
