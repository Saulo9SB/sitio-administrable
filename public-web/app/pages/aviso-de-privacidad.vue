<script setup lang="ts">
/**
 * Aviso de privacidad (PUB-010): el texto capturado en el admin, con sus saltos de línea. Se pinta
 * como texto (nunca HTML). Sin texto → 404.
 */
const { data, error } = await useFetch<{ texto: string }>('/api/aviso-privacidad', { key: 'aviso-privacidad' })
if (error.value?.statusCode === 404 || (!error.value && !data.value)) {
  throw createError({ statusCode: 404, statusMessage: 'Página no encontrada', fatal: true })
}

useHead({ title: 'Aviso de privacidad' })
</script>

<template>
  <ErrorServicio v-if="error" @reintentar="() => refreshNuxtData('aviso-privacidad')" />
  <article v-else class="contenedor aviso">
    <h1>Aviso de privacidad</h1>
    <div class="aviso__texto" data-testid="aviso-texto">{{ data?.texto }}</div>
  </article>
</template>

<style scoped>
.aviso {
  max-width: 70ch;
  padding-block: 2rem;
}

.aviso__texto {
  white-space: pre-line;
  overflow-wrap: anywhere;
}
</style>
