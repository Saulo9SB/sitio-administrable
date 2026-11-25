<script setup lang="ts">
import { useRoute } from 'vue-router'

const route = useRoute()
</script>

<template>
  <section class="vista">
    <h1>{{ route.meta.titulo }}</h1>
    <p class="texto-secundario">Esta pantalla se construye en una próxima tarea.</p>
  </section>
</template>
