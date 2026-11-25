<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import Textarea from 'primevue/textarea'

/**
 * Confirmación de una acción irreversible o destructiva (cancelar, reembolsar, desactivar).
 * El mensaje dice la consecuencia; el botón que cierra sin hacer nada se llama "Volver"
 * (nunca "Cancelar" junto a "Cancelar pedido"). Escape y "Volver" cierran sin confirmar.
 */
const props = withDefaults(
  defineProps<{
    titulo: string
    /** Consecuencia, en una o dos frases: "Se regresarán 3 productos al inventario." */
    mensaje: string
    /** Texto del botón que confirma: "Cancelar pedido", "Eliminar sección"… */
    accion: string
    peligro?: boolean
    /** Si se indica, pide un motivo obligatorio con esta etiqueta. */
    motivo?: string
    procesando?: boolean
  }>(),
  { peligro: true, motivo: undefined, procesando: false },
)

const visible = defineModel<boolean>('visible', { required: true })
const emit = defineEmits<{ confirmar: [motivo: string | undefined] }>()

const MIN_MOTIVO = 5
const id = useId()
const texto = ref('')
const intento = ref(false)

const errorMotivo = computed(() => {
  if (!props.motivo || !intento.value) return ''
  return texto.value.trim().length < MIN_MOTIVO
    ? `Escribe el motivo (al menos ${MIN_MOTIVO} caracteres).`
    : ''
})

watch(visible, (abierto) => {
  if (abierto) {
    texto.value = ''
    intento.value = false
  }
})

function confirmar() {
  intento.value = true
  if (errorMotivo.value) return
  emit('confirmar', props.motivo ? texto.value.trim() : undefined)
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    modal
    :header="titulo"
    :closable="!procesando"
    :close-on-escape="!procesando"
    :draggable="false"
    class="confirmar-accion"
    :pt="{ root: { 'data-testid': 'confirmar-accion' } }"
  >
    <p :id="`${id}-mensaje`" class="confirmar-accion__mensaje">{{ mensaje }}</p>

    <div v-if="motivo" class="confirmar-accion__campo">
      <label :for="`${id}-motivo`">{{ motivo }}</label>
      <Textarea
        :id="`${id}-motivo`"
        v-model="texto"
        rows="3"
        auto-resize
        :invalid="!!errorMotivo"
        :aria-describedby="errorMotivo ? `${id}-error` : undefined"
        :disabled="procesando"
        autofocus
      />
      <small v-if="errorMotivo" :id="`${id}-error`" class="confirmar-accion__error" role="alert">
        <i class="pi pi-exclamation-circle" aria-hidden="true" /> {{ errorMotivo }}
      </small>
    </div>

    <template #footer>
      <Button
        label="Volver"
        severity="secondary"
        text
        :disabled="procesando"
        :autofocus="!motivo"
        @click="visible = false"
      />
      <Button
        :label="accion"
        :severity="peligro ? 'danger' : undefined"
        :loading="procesando"
        data-testid="confirmar-accion-boton"
        @click="confirmar"
      />
    </template>
  </Dialog>
</template>

<style scoped>
.confirmar-accion__mensaje {
  margin: 0 0 1rem;
  max-width: 32rem;
}
.confirmar-accion__campo {
  display: flex;
  flex-direction: column;
  gap: 0.375rem;
}
.confirmar-accion__campo label {
  font-weight: 600;
}
.confirmar-accion__error {
  color: var(--danger-text);
}
</style>
