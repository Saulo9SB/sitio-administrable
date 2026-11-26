<script setup lang="ts">
// Página provisional: el checkout llega con PUB-026 y siguientes. Evita un enlace roto desde el carrito.
useHead({ title: 'Confirmar pedido' })
</script>

<template>
  <section class="contenedor pagina">
    <h1>Confirmar pedido</h1>
    <p>Muy pronto podrás confirmar tu pedido desde aquí. Tu carrito queda guardado.</p>
    <NuxtLink to="/carrito">Volver al carrito</NuxtLink>
  </section>
</template>
