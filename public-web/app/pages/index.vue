<script setup lang="ts">
/**
 * Home (PUB-004): hero con título y objetivo desde la BD, seguido de las secciones de imágenes en
 * el orden del admin. Si la API falla se muestra un error amable con reintento, dentro del layout
 * (encabezado y navegación siguen funcionando, PUB-012).
 */
const { data: pagina, error, refresh } = await usePagina()
const { imagesOrigin } = useRuntimeConfig().public

useHead(() => ({
  title: pagina.value?.home.title,
  meta: pagina.value ? [{ name: 'description', content: pagina.value.home.objective }] : [],
}))
</script>

<template>
  <ErrorServicio v-if="error || !pagina" @reintentar="refresh()" />
  <div v-else>
    <InicioHero :home="pagina.home" :origen="imagesOrigin" />
    <SeccionInicio v-for="seccion in pagina.sections" :key="seccion.id" :seccion="seccion" :origen="imagesOrigin" />
  </div>
</template>
