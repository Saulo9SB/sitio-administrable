<script setup lang="ts">
import { computed, ref } from 'vue'
import { ImageOff } from 'lucide-vue-next'
import { srcsetImagen, urlImagen } from '../utils/imagenes'

/**
 * Imagen responsiva (PUB-005): `srcset` 400/800/1600 en WebP con `sizes`, dimensiones para que no
 * salte el diseño (CLS) y `loading="lazy"` salvo la imagen principal (`prioridad`, el hero), que se
 * pide de inmediato. Si la imagen no carga se muestra un recuadro con icono en lugar de una rota.
 */
const props = withDefaults(
  defineProps<{
    /** Clave base en R2: `home/ab12`. */
    clave: string
    alt: string
    /** Origen de las imágenes (runtimeConfig.public.imagesOrigin). */
    origen: string
    ancho?: number
    alto?: number
    /** Ancho que ocupará la imagen, para que el navegador elija la variante: "(min-width: 768px) 50vw, 100vw". */
    sizes?: string
    /** Imagen principal de la página (LCP): sin lazy y con prioridad alta. */
    prioridad?: boolean
  }>(),
  { ancho: undefined, alto: undefined, sizes: '100vw', prioridad: false },
)

const fallo = ref(false)
const srcset = computed(() => srcsetImagen(props.origen, props.clave))
const src = computed(() => urlImagen(props.origen, props.clave, 800))
const proporcion = computed(() => (props.ancho && props.alto ? `${props.ancho} / ${props.alto}` : undefined))
</script>

<template>
  <div v-if="fallo" class="imagen-fallo" role="img" :aria-label="alt" :style="{ aspectRatio: proporcion }" data-testid="imagen-fallo">
    <ImageOff :size="32" aria-hidden="true" />
  </div>
  <img
    v-else
    :src="src"
    :srcset="srcset"
    :sizes="sizes"
    :alt="alt"
    :width="ancho"
    :height="alto"
    :loading="prioridad ? 'eager' : 'lazy'"
    :fetchpriority="prioridad ? 'high' : 'auto'"
    decoding="async"
    class="imagen"
    @error="fallo = true"
  >
</template>

<style scoped>
.imagen {
  display: block;
  width: 100%;
  height: auto;
}

.imagen-fallo {
  display: grid;
  place-items: center;
  width: 100%;
  min-height: 8rem;
  background: var(--surface-muted, #f4f4f5);
  color: var(--text-muted, #71717a);
  border-radius: var(--radius-md, 0.5rem);
}
</style>
