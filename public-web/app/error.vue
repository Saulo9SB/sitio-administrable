<script setup lang="ts">
import type { NuxtError } from '#app'

/**
 * Página de error global (PUB-012): cualquier error no controlado muestra un mensaje amable con
 * reintento, nunca una pantalla en blanco ni detalles internos.
 */
const props = defineProps<{ error: NuxtError }>()
const noEncontrado = computed(() => props.error.statusCode === 404)

useHead({ title: noEncontrado.value ? 'Página no encontrada' : 'Algo salió mal' })

function reintentar() {
  clearError({ redirect: noEncontrado.value ? '/' : useRoute().fullPath })
}
</script>

<template>
  <NuxtLayout>
    <section class="contenedor error-global" role="alert">
      <h1>{{ noEncontrado ? 'No encontramos esta página' : 'Algo salió mal' }}</h1>
      <p v-if="noEncontrado">Puede que el enlace haya cambiado. Te llevamos al inicio.</p>
      <p v-else>Intenta de nuevo en unos segundos.</p>
      <button type="button" class="error-global__boton" @click="reintentar">
        {{ noEncontrado ? 'Ir al inicio' : 'Reintentar' }}
      </button>
    </section>
  </NuxtLayout>
</template>

<style scoped>
.error-global {
  display: grid;
  justify-items: center;
  gap: 0.75rem;
  padding-block: 4rem;
  text-align: center;
}

.error-global__boton {
  min-height: 44px;
  padding: 0.5rem 1.25rem;
  border: 0;
  border-radius: var(--radius-md, 0.5rem);
  background: var(--primary);
  color: var(--on-primary);
  font: inherit;
  cursor: pointer;
}
</style>
