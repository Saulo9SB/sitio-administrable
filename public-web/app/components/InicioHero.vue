<script setup lang="ts">
import ImagenResponsiva from './ImagenResponsiva.vue'
import type { Pagina } from '../utils/pagina'

/**
 * Hero del Home (PUB-004): imagen a todo el ancho con prioridad de carga (es la imagen principal,
 * LCP). Sin imagen, fondo del color de marca. El título se ajusta en pantallas chicas y un título
 * largo se parte en vez de desbordar.
 */
defineProps<{ home: Pagina['home']; origen: string }>()
</script>

<template>
  <section class="hero" :class="{ 'hero--sin-imagen': !home.heroImage }" data-testid="hero">
    <ImagenResponsiva
      v-if="home.heroImage"
      class="hero__imagen"
      :clave="home.heroImage.key"
      :alt="home.heroImage.alt"
      :origen="origen"
      :ancho="home.heroImage.width"
      :alto="home.heroImage.height"
      sizes="100vw"
      prioridad
    />
    <div class="hero__texto contenedor">
      <h1 class="hero__titulo">{{ home.title }}</h1>
      <p class="hero__objetivo">{{ home.objective }}</p>
    </div>
  </section>
</template>

<style scoped>
.hero {
  position: relative;
  display: grid;
}

.hero__imagen {
  grid-area: 1 / 1;
  max-height: 70vh;
  object-fit: cover;
}

.hero__texto {
  grid-area: 1 / 1;
  align-self: end;
  padding-block: 2rem;
  color: #fff;
  text-shadow: 0 1px 3px rgb(0 0 0 / 0.6);
}

.hero--sin-imagen {
  background: var(--primary);
  color: var(--on-primary);
}

.hero--sin-imagen .hero__texto {
  color: var(--on-primary);
  text-shadow: none;
  padding-block: 3rem;
}

.hero__titulo {
  margin: 0 0 0.5rem;
  font-size: clamp(1.75rem, 5vw, 3rem);
  line-height: 1.15;
  overflow-wrap: anywhere;
}

.hero__objetivo {
  margin: 0;
  max-width: 60ch;
  font-size: clamp(1rem, 2.5vw, 1.25rem);
  overflow-wrap: anywhere;
}
</style>
