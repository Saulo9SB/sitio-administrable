<script setup lang="ts">
import { computed, ref } from 'vue'
import { ImageOff } from 'lucide-vue-next'
import ImagenLightbox from './ImagenLightbox.vue'
import ImagenResponsiva from './ImagenResponsiva.vue'
import type { ImagenProducto } from '../utils/catalogo'

/**
 * PUB-020: galería de la ficha. Foto grande (prioridad de carga) y miniaturas para cambiarla;
 * tocar la grande la abre en el lightbox. Sin fotos, un recuadro con icono.
 */
const props = defineProps<{ imagenes: ImagenProducto[]; origen: string; nombre: string }>()
const indice = ref(0)
const ampliada = ref(false)
const actual = computed(() => props.imagenes[indice.value] ?? props.imagenes[0])
</script>

<template>
  <div class="galeria" data-testid="galeria">
    <template v-if="actual">
      <button type="button" class="galeria__principal" :aria-label="`Ampliar foto: ${actual.alt}`" @click="ampliada = true">
        <ImagenResponsiva
          :clave="actual.key"
          :alt="actual.alt"
          :origen="origen"
          :ancho="actual.width"
          :alto="actual.height"
          sizes="(min-width: 768px) 50vw, 100vw"
          prioridad
        />
      </button>
      <ul v-if="imagenes.length > 1" class="galeria__miniaturas">
        <li v-for="(img, i) in imagenes" :key="img.key">
          <button
            type="button"
            :aria-label="`Ver foto ${i + 1} de ${imagenes.length}`"
            :aria-pressed="i === indice"
            :data-testid="`miniatura-${i}`"
            @click="indice = i"
          >
            <ImagenResponsiva :clave="img.key" :alt="''" :origen="origen" :ancho="img.width" :alto="img.height" sizes="80px" />
          </button>
        </li>
      </ul>
      <ImagenLightbox
        v-model:abierto="ampliada"
        :clave="actual.key"
        :alt="actual.alt"
        :origen="origen"
        :ancho="actual.width"
        :alto="actual.height"
      />
    </template>
    <div v-else class="galeria__sin-foto" data-testid="sin-foto">
      <ImageOff aria-hidden="true" :size="48" />
      <span>{{ nombre }} aún no tiene foto</span>
    </div>
  </div>
</template>

<style scoped>
.galeria {
  display: grid;
  gap: var(--space-2);
}
.galeria__principal {
  display: block;
  padding: 0;
  border: 0;
  border-radius: var(--radius-md);
  overflow: hidden;
  background: var(--surface-sunken);
  cursor: zoom-in;
}
.galeria__principal :deep(img) {
  width: 100%;
  height: auto;
  aspect-ratio: 1;
  object-fit: contain;
}
.galeria__miniaturas {
  display: flex;
  gap: var(--space-2);
  margin: 0;
  padding: 0;
  list-style: none;
  overflow-x: auto;
}
.galeria__miniaturas button {
  width: 64px;
  height: 64px;
  padding: 0;
  border: 2px solid transparent;
  border-radius: var(--radius-md);
  overflow: hidden;
  background: var(--surface-sunken);
  cursor: pointer;
}
.galeria__miniaturas button[aria-pressed='true'] {
  border-color: var(--primary);
}
.galeria__miniaturas :deep(img) {
  width: 100%;
  height: 100%;
  object-fit: cover;
}
.galeria__sin-foto {
  display: grid;
  place-items: center;
  gap: var(--space-2);
  aspect-ratio: 1;
  border-radius: var(--radius-md);
  background: var(--surface-sunken);
  color: var(--text-muted);
}
</style>
