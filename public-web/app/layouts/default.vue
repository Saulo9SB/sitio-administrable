<script setup lang="ts">
/** Layout público: encabezado, contenido y footer dinámico (PUB-009). */
const { data: pagina } = usePagina()
const { nombre } = useIdentidad()
const { imagesOrigin } = useRuntimeConfig().public
</script>

<template>
  <div>
    <a href="#contenido" class="saltar">Saltar al contenido</a>
    <AppEncabezado />
    <main id="contenido" tabindex="-1">
      <slot />
    </main>
    <PieDePagina :footer="pagina?.footer ?? null" :nombre="nombre" :origen="imagesOrigin" />
  </div>
</template>
