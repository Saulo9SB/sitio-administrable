<script setup lang="ts">
const { data: health } = await useFetch('/api/health')
</script>

<template>
  <section class="contenedor pagina">
    <h1>Sitio en construcción</h1>
    <p data-testid="health">Servidor: {{ health?.status ?? 'sin respuesta' }}</p>
  </section>
</template>
