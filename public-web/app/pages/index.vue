<script setup lang="ts">
/**
 * Home (PUB-004): hero con título y objetivo desde la BD, seguido de las secciones de imágenes en
 * el orden del admin. Si la API falla se muestra un error amable con reintento, dentro del layout
 * (encabezado y navegación siguen funcionando, PUB-012).
 */
const { data: pagina, error, refresh } = await usePagina()
const { imagesOrigin } = useRuntimeConfig().public

// PUB-011: título, descripción, Open Graph (la imagen es el hero) y JSON-LD LocalBusiness.
const { nombre } = useIdentidad()
const urlSitio = useRequestURL().origin
const imagenOg = computed(() =>
  pagina.value?.home.heroImage && imagesOrigin ? urlImagen(imagesOrigin, pagina.value.home.heroImage.key, 1600) : undefined,
)

useSeoMeta({
  title: () => pagina.value?.home.title,
  description: () => pagina.value?.home.objective,
  ogTitle: () => pagina.value?.home.title,
  ogDescription: () => pagina.value?.home.objective,
  ogType: 'website',
  ogUrl: urlSitio,
  ogImage: () => imagenOg.value,
  ogImageAlt: () => pagina.value?.home.heroImage?.alt,
  twitterCard: () => (imagenOg.value ? 'summary_large_image' : 'summary'),
})

useHead(() => ({
  script: pagina.value
    ? [{ type: 'application/ld+json', innerHTML: jsonLdSeguro(jsonLdNegocio(pagina.value, nombre, imagesOrigin, urlSitio)) }]
    : [],
}))
</script>

<template>
  <ErrorServicio v-if="error || !pagina" @reintentar="refresh()" />
  <div v-else>
    <InicioHero :home="pagina.home" :origen="imagesOrigin" />
    <SeccionInicio v-for="seccion in pagina.sections" :key="seccion.id" :seccion="seccion" :origen="imagesOrigin" />
  </div>
</template>
