<script setup lang="ts">
import { ref, watch } from 'vue'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputNumber from 'primevue/inputnumber'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import type { Existencia } from './inventario'

/**
 * ADM-027: existencia mínima de un producto en un almacén (API-045). Cuando el disponible queda
 * en el mínimo o por debajo, el renglón aparece en las alertas. 0 = sin alerta.
 */
const props = defineProps<{ existencia?: Existencia }>()
const visible = defineModel<boolean>('visible', { required: true })
const emit = defineEmits<{ guardado: [existencia: Existencia] }>()

const form = useErroresFormulario()
const minimo = ref<number | null>(0)
const guardando = ref(false)

watch(visible, (abierto) => {
  if (!abierto) return
  form.limpiar()
  minimo.value = props.existencia?.minimo ?? 0
})

async function guardar() {
  const e = props.existencia
  if (!e) return
  form.limpiar()
  if (minimo.value === null || minimo.value < 0) {
    form.fijar('minimo', 'El mínimo no puede ser negativo (0 = sin alerta).')
    return
  }
  guardando.value = true
  try {
    const r = await api<Existencia>(`/inventory/${e.productoId}/${e.almacenId}/minimum`, {
      method: 'PUT',
      body: { minimo: minimo.value },
    })
    emit('guardado', r)
    visible.value = false
  } catch (err) {
    form.capturar(err)
  } finally {
    guardando.value = false
  }
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    modal
    header="Existencia mínima"
    :draggable="false"
    :pt="{ root: { 'data-testid': 'dialogo-minimo' } }"
  >
    <ResumenErrores
      :errores="form.resumen.value"
      :general="form.general.value"
      :etiquetas="{ minimo: 'Mínimo' }"
    />
    <p v-if="existencia" class="minimo__producto">
      {{ existencia.productoNombre }} en {{ existencia.almacenCodigo }}
      {{ existencia.almacenNombre }} · disponible {{ existencia.disponible }}
    </p>
    <form id="form-minimo" class="minimo__form" @submit.prevent="guardar">
      <label for="minimo-valor">Avisar cuando el disponible llegue a</label>
      <InputNumber
        v-model="minimo"
        input-id="minimo-valor"
        show-buttons
        :min="0"
        :max-fraction-digits="3"
        locale="es-MX"
        :invalid="!!form.de('minimo')"
        data-testid="minimo-valor"
      />
      <small class="texto-secundario">0 = sin alerta.</small>
    </form>
    <template #footer>
      <Button label="Volver" severity="secondary" text @click="visible = false" />
      <Button
        type="submit"
        form="form-minimo"
        label="Guardar mínimo"
        :loading="guardando"
        data-testid="guardar-minimo"
      />
    </template>
  </Dialog>
</template>

<style scoped>
.minimo__producto {
  margin-top: 0;
  font-weight: 600;
}
.minimo__form {
  display: grid;
  gap: 0.5rem;
  min-width: min(22rem, 80vw);
}
</style>
