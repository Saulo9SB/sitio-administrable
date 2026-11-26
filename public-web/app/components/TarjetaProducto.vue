<script setup lang="ts">
import { computed } from 'vue'
import { ImageOff } from 'lucide-vue-next'
import ImagenResponsiva from './ImagenResponsiva.vue'
import { estadoExistencia, formatearPrecio, type ProductoResumen } from '../utils/catalogo'

/**
 * PUB-018/PUB-019: tarjeta del catálogo. Toda la tarjeta enlaza a la ficha; el botón "Agregar"
 * pone la cantidad mínima en el carrito y se deshabilita si está agotado. Precio por unidad
 * ("$18.50 / m") y "Últimas N" cuando queda poco.
 */
const props = defineProps<{ producto: ProductoResumen; origen: string; umbral: number }>()
const emit = defineEmits<{ agregar: [producto: ProductoResumen] }>()
const estado = computed(() => estadoExistencia(props.producto, props.umbral))
const quedan = computed(() => {
  const d = props.producto.disponible
  return `${Number(d.toFixed(props.producto.unidad.decimales))} ${props.producto.unidad.abreviatura}`
})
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
      <div v-else class="tarjeta__sin-imagen" data-testid="sin-imagen">
        <ImageOff aria-hidden="true" :size="32" />
        <span class="solo-lectores">Sin foto</span>
      </div>
    </div>
    <h2 class="tarjeta__nombre">
      <NuxtLink :to="`/productos/${producto.slug}`" class="tarjeta__enlace">{{ producto.nombre }}</NuxtLink>
    </h2>
    <p class="tarjeta__precio" data-testid="precio">
      {{ formatearPrecio(producto.precio) }} / {{ producto.unidad.abreviatura }}
    </p>
    <p v-if="estado === 'agotado'" class="tarjeta__estado" data-testid="estado">Agotado</p>
    <p v-else-if="estado === 'pocas'" class="tarjeta__estado tarjeta__estado--pocas" data-testid="estado">
      Últimas {{ quedan }}
    </p>
    <button
      type="button"
      class="tarjeta__agregar"
      :disabled="estado === 'agotado'"
      data-testid="agregar"
      @click="emit('agregar', producto)"
    >
      {{ estado === 'agotado' ? 'Agotado' : 'Agregar' }}<span class="solo-lectores"> {{ producto.nombre }}</span>
    </button>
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
  display: grid;
  place-items: center;
  width: 100%;
  height: 100%;
  color: var(--text-muted);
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
/* Toda la tarjeta es clicable sin anidar enlaces; el botón queda por encima. */
.tarjeta__enlace::after {
  content: '';
  position: absolute;
  inset: 0;
}
.tarjeta__enlace:focus-visible {
  outline: none;
}
.tarjeta:has(.tarjeta__enlace:focus-visible) {
  outline: 2px solid var(--focus, var(--primary));
  outline-offset: 4px;
  border-radius: var(--radius-md);
}
.tarjeta__precio {
  margin: 0;
  font-weight: 700;
  font-variant-numeric: tabular-nums;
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
.tarjeta__agregar {
  position: relative;
  z-index: 1;
  min-height: var(--size-touch);
  border: 1px solid var(--primary);
  border-radius: var(--radius-md);
  background: var(--primary);
  color: var(--on-primary, #fff);
  font-weight: 600;
  cursor: pointer;
}
.tarjeta__agregar:disabled {
  border-color: var(--border);
  background: var(--surface-sunken);
  color: var(--text-muted);
  cursor: not-allowed;
}
</style>
