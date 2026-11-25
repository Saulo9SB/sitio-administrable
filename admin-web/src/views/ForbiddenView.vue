<script setup lang="ts">
import Button from 'primevue/button'
</script>

<template>
  <section class="vista vista-estado" data-testid="forbidden">
    <i class="pi pi-lock" aria-hidden="true"></i>
    <h1>No tienes permiso para ver esta pantalla</h1>
    <p class="texto-secundario">Si crees que deberías tener acceso, pídelo a un administrador.</p>
    <RouterLink to="/" custom v-slot="{ navigate }">
      <Button label="Ir al inicio" icon="pi pi-home" @click="navigate" />
    </RouterLink>
  </section>
</template>
