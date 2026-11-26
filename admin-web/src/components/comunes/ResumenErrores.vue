<script setup lang="ts">
import Button from 'primevue/button'
import Message from 'primevue/message'

/**
 * Resumen de errores arriba del formulario (ADM-002). Cada error enlaza a su campo
 * (`#campo-<nombre>`). Un error de red ofrece "Reintentar".
 */
defineProps<{
  errores: { campo: string; mensaje: string }[]
  general?: string
  reintentar?: () => unknown
  /** Nombre visible de cada campo: { nombre: 'Nombre' }. */
  etiquetas?: Record<string, string>
}>()
</script>

<template>
  <Message
    v-if="errores.length > 0 || general"
    severity="error"
    role="alert"
    class="resumen-errores"
    data-testid="resumen-errores"
  >
    <p v-if="general" class="resumen-errores__general">{{ general }}</p>
    <template v-if="errores.length > 0">
      <p>Revisa estos datos:</p>
      <ul>
        <li v-for="(e, i) in errores" :key="i">
          <a :href="`#campo-${e.campo}`">{{ etiquetas?.[e.campo] ?? e.campo }}</a
          >: {{ e.mensaje }}
        </li>
      </ul>
    </template>
    <Button
      v-if="reintentar"
      label="Reintentar"
      icon="pi pi-refresh"
      size="small"
      severity="secondary"
      data-testid="reintentar"
      @click="reintentar()"
    />
  </Message>
</template>

<style scoped>
.resumen-errores {
  margin-bottom: 1rem;
}

.resumen-errores ul {
  margin: 0.25rem 0 0.5rem;
  padding-left: 1.25rem;
}

.resumen-errores__general {
  margin: 0 0 0.5rem;
}
</style>
