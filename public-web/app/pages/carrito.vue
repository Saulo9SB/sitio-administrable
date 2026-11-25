<script setup lang="ts">
// Página provisional: el carrito llega con PUB-022.
useHead({ title: 'Carrito' })
</script>

<template>
  <section class="contenedor pagina">
    <h1>Carrito</h1>
    <p>Tu carrito está vacío.</p>
    <NuxtLink to="/productos">Ver productos</NuxtLink>
  </section>
</template>
