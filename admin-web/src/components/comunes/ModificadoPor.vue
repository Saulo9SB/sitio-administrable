<script setup lang="ts">
import { computed } from 'vue'

/** ADM-012: quién y cuándo modificó el registro por última vez (D-11). */
const props = defineProps<{ modificado?: { updatedAt: string; updatedBy: string } | null }>()

const fecha = computed(() =>
  props.modificado
    ? new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeStyle: 'short' }).format(
        new Date(props.modificado.updatedAt),
      )
    : '',
)
</script>

<template>
  <p v-if="modificado" class="modificado texto-secundario" data-testid="modificado-por">
    Modificado por <strong>{{ modificado.updatedBy }}</strong> el {{ fecha }}
  </p>
</template>

<style scoped>
.modificado {
  margin: 0.25rem 0 1rem;
  font-size: 0.875rem;
}
</style>
