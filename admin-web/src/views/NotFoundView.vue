<script setup lang="ts">
import Button from 'primevue/button'
</script>

<template>
  <section class="vista vista-estado" data-testid="not-found">
    <i class="pi pi-compass" aria-hidden="true"></i>
    <h1>No encontramos esta pantalla</h1>
    <p class="texto-secundario">Revisa la dirección o vuelve al inicio.</p>
    <RouterLink to="/" custom v-slot="{ navigate }">
      <Button label="Ir al inicio" icon="pi pi-home" @click="navigate" />
    </RouterLink>
  </section>
</template>
