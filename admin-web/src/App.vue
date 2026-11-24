<script setup lang="ts">
import { RouterView } from 'vue-router'
</script>

<template>
  <header class="app-header">
    <strong>Administración del sitio</strong>
  </header>

  <main class="app-main">
    <RouterView />
  </main>
</template>

<style scoped>
.app-header {
  padding: 1rem 1.5rem;
  border-bottom: 1px solid var(--p-content-border-color);
}

.app-main {
  padding: 1.5rem;
}
</style>
