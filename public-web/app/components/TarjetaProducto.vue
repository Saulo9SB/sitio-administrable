<script setup lang="ts">
import { computed } from 'vue'
import ImagenResponsiva from './ImagenResponsiva.vue'
import { estadoExistencia, formatearPrecio, type ProductoResumen } from '../utils/catalogo'

/** PUB-018: tarjeta del catálogo. Toda la tarjeta enlaza a la ficha (PUB-019). */
const props = defineProps<{ producto: ProductoResumen; origen: string; umbral: number }>()
const estado = computed(() => estadoExistencia(props.producto, props.umbral))
</script>

<template>
  <article class="tarjeta" :class="{ 'tarjeta--agotado': estado === 'agotado' }" data-testid="tarjeta-producto">
    <div class="tarjeta__imagen">
      <ImagenResponsiva
        v-if="producto.imagen"
        :clave="producto.imagen.key"
        :alt="producto.imagen.alt"
        :origen="origen"
        :ancho="producto.imagen.width"
        :alto="producto.imagen.height"
        sizes="(min-width: 1024px) 25vw, (min-width: 640px) 33vw, 50vw"
      />
      <div v-else class="tarjeta__sin-imagen" aria-hidden="true" />
    </div>
    <h2 class="tarjeta__nombre">
      <NuxtLink :to="`/productos/${producto.slug}`" class="tarjeta__enlace">{{ producto.nombre }}</NuxtLink>
    </h2>
    <p class="tarjeta__precio">
      {{ formatearPrecio(producto.precio) }}
      <span class="tarjeta__unidad">/ {{ producto.unidad.abreviatura }}</span>
    </p>
    <p v-if="estado === 'agotado'" class="tarjeta__estado" data-testid="estado">Agotado</p>
    <p v-else-if="estado === 'pocas'" class="tarjeta__estado tarjeta__estado--pocas" data-testid="estado">
      Últimas piezas
    </p>
  </article>
</template>

<style scoped>
.tarjeta {
  position: relative;
  display: grid;
  gap: var(--space-1);
  align-content: start;
}
.tarjeta__imagen {
  aspect-ratio: 1;
  overflow: hidden;
  border-radius: var(--radius-md);
  background: var(--surface-sunken);
}
.tarjeta__imagen :deep(img) {
  width: 100%;
  height: 100%;
  object-fit: cover;
}
.tarjeta__sin-imagen {
  width: 100%;
  height: 100%;
}
.tarjeta__nombre {
  margin: 0;
  font: var(--text-body);
  font-weight: 600;
}
.tarjeta__enlace {
  color: var(--text);
  text-decoration: none;
}
/* Toda la tarjeta es clicable sin anidar enlaces. */
.tarjeta__enlace::after {
  content: '';
  position: absolute;
  inset: 0;
}
.tarjeta__enlace:focus-visible {
  outline: none;
}
.tarjeta:focus-within {
  outline: 2px solid var(--focus, var(--primary));
  outline-offset: 4px;
  border-radius: var(--radius-md);
}
.tarjeta__precio {
  margin: 0;
  font-weight: 700;
  font-variant-numeric: tabular-nums;
}
.tarjeta__unidad {
  color: var(--text-muted);
  font-weight: 400;
}
.tarjeta__estado {
  margin: 0;
  color: var(--text-muted);
  font: var(--text-label, inherit);
}
.tarjeta__estado--pocas {
  color: var(--warning, var(--accent));
}
.tarjeta--agotado .tarjeta__imagen {
  opacity: 0.6;
}
</style>
