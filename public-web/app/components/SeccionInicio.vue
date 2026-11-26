<script setup lang="ts">
import { computed, ref } from 'vue'
import { ChevronLeft, ChevronRight } from 'lucide-vue-next'
import ImagenLightbox from './ImagenLightbox.vue'
import ImagenResponsiva from './ImagenResponsiva.vue'
import { layoutSeccion, tituloSeccionId, type SeccionPagina } from '../utils/pagina'

/**
 * Sección de imágenes del Home: título y descripción opcionales y sus imágenes con leyenda en uno
 * de tres layouts (`grid`, `carousel` o `alternating`). Cada imagen abre el lightbox (PUB-005).
 * Una sección sin título, descripción ni imágenes no se pinta.
 */
const props = defineProps<{ seccion: SeccionPagina; origen: string }>()

const layout = computed(() => layoutSeccion(props.seccion.layout))
const tituloId = computed(() => tituloSeccionId(props.seccion.id))
const vacia = computed(() => !props.seccion.title && !props.seccion.description && props.seccion.images.length === 0)

const seleccion = ref<number | null>(null)
const abierto = computed({
  get: () => seleccion.value !== null,
  set: (v) => {
    if (!v) seleccion.value = null
  },
})
const imagenAbierta = computed(() => (seleccion.value === null ? null : props.seccion.images[seleccion.value] ?? null))

const SIZES = {
  grid: '(min-width: 992px) 33vw, (min-width: 768px) 50vw, 100vw',
  carousel: '(min-width: 768px) 40vw, 85vw',
  alternating: '(min-width: 768px) 50vw, 100vw',
} as const

const pista = ref<HTMLElement>()
function desplazar(direccion: 1 | -1) {
  const p = pista.value
  if (!p) return
  const reducir = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
  p.scrollBy({ left: direccion * p.clientWidth * 0.8, behavior: reducir ? 'auto' : 'smooth' })
}
</script>

<template>
  <section
    v-if="!vacia"
    class="seccion contenedor"
    :class="`seccion--${layout}`"
    :aria-labelledby="seccion.title ? tituloId : undefined"
    :aria-label="seccion.title ? undefined : 'Galería'"
    data-testid="seccion"
  >
    <header v-if="seccion.title || seccion.description" class="seccion__encabezado">
      <h2 v-if="seccion.title" :id="tituloId" class="seccion__titulo">{{ seccion.title }}</h2>
      <p v-if="seccion.description" class="seccion__descripcion">{{ seccion.description }}</p>
    </header>

    <div v-if="seccion.images.length" class="seccion__marco">
      <ul
        ref="pista"
        class="seccion__imagenes"
        :tabindex="layout === 'carousel' ? 0 : undefined"
        :aria-label="layout === 'carousel' ? 'Imágenes; desliza para ver más' : undefined"
      >
        <li v-for="(img, i) in seccion.images" :key="img.key" class="seccion__item">
          <figure class="seccion__figura">
            <button type="button" class="seccion__abrir" :aria-label="`Ver imagen ampliada: ${img.caption || img.alt}`" @click="seleccion = i">
              <ImagenResponsiva
                class="seccion__imagen"
                :clave="img.key"
                :alt="img.alt"
                :origen="origen"
                :ancho="img.width"
                :alto="img.height"
                :sizes="SIZES[layout]"
              />
            </button>
            <figcaption v-if="img.caption" class="seccion__leyenda">{{ img.caption }}</figcaption>
          </figure>
        </li>
      </ul>

      <div v-if="layout === 'carousel' && seccion.images.length > 1" class="seccion__controles">
        <button type="button" class="seccion__flecha" aria-label="Imagen anterior" data-testid="anterior" @click="desplazar(-1)">
          <ChevronLeft :size="24" aria-hidden="true" />
        </button>
        <button type="button" class="seccion__flecha" aria-label="Imagen siguiente" data-testid="siguiente" @click="desplazar(1)">
          <ChevronRight :size="24" aria-hidden="true" />
        </button>
      </div>
    </div>

    <ImagenLightbox
      v-if="imagenAbierta"
      v-model:abierto="abierto"
      :clave="imagenAbierta.key"
      :alt="imagenAbierta.alt"
      :leyenda="imagenAbierta.caption ?? undefined"
      :ancho="imagenAbierta.width"
      :alto="imagenAbierta.height"
      :origen="origen"
    />
  </section>
</template>

<style scoped>
.seccion {
  padding-block: var(--space-12);
}

.seccion + .seccion {
  border-top: 1px solid var(--border);
}

.seccion__encabezado {
  margin-bottom: var(--space-6);
  max-width: 70ch;
}

.seccion__titulo {
  font: var(--text-display);
  letter-spacing: var(--text-display-tracking);
  margin: 0 0 var(--space-2);
  overflow-wrap: anywhere;
}

.seccion__descripcion {
  margin: 0;
  color: var(--text-muted);
  overflow-wrap: anywhere;
  white-space: pre-line;
}

.seccion__imagenes {
  list-style: none;
  margin: 0;
  padding: 0;
}

.seccion__figura {
  margin: 0;
}

.seccion__abrir {
  display: block;
  width: 100%;
  padding: 0;
  border: 0;
  border-radius: var(--radius-lg);
  overflow: hidden;
  background: var(--surface-sunken);
  cursor: zoom-in;
}

.seccion__imagen {
  transition: transform var(--duration-slow) var(--ease-standard);
}

.seccion__abrir:hover .seccion__imagen {
  transform: scale(1.03);
}

.seccion__leyenda {
  margin-top: var(--space-2);
  font: var(--text-body-sm);
  color: var(--text-muted);
  overflow-wrap: anywhere;
}

/* grid: columnas que se acomodan solas; recorte uniforme 4:3 */
.seccion--grid .seccion__imagenes {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(100%, 18rem), 1fr));
  gap: var(--space-6);
}

.seccion--grid .seccion__imagen {
  aspect-ratio: 4 / 3;
  object-fit: cover;
}

/* carousel: desplazamiento horizontal con scroll-snap; en pantallas chicas se asoma la siguiente */
.seccion--carousel .seccion__imagenes {
  display: flex;
  gap: var(--space-4);
  overflow-x: auto;
  scroll-snap-type: x mandatory;
  scroll-padding-inline: var(--space-1);
  padding-bottom: var(--space-2);
  overscroll-behavior-x: contain;
}

.seccion--carousel .seccion__item {
  flex: 0 0 85%;
  scroll-snap-align: start;
}

@media (min-width: 768px) {
  .seccion--carousel .seccion__item {
    flex-basis: calc(40% - var(--space-4));
  }
}

.seccion--carousel .seccion__imagen {
  aspect-ratio: 4 / 3;
  object-fit: cover;
}

.seccion__controles {
  display: flex;
  justify-content: flex-end;
  gap: var(--space-2);
  margin-top: var(--space-3);
}

.seccion__flecha {
  display: grid;
  place-items: center;
  min-width: var(--size-touch);
  min-height: var(--size-touch);
  border: 1px solid var(--border-strong);
  border-radius: var(--radius-full);
  background: var(--surface);
  color: var(--text);
  cursor: pointer;
}

.seccion__flecha:hover {
  background: var(--surface-sunken);
}

/* alternating: imagen y leyenda lado a lado, alternando el lado en cada fila */
.seccion--alternating .seccion__imagenes {
  display: grid;
  gap: var(--space-10);
}

@media (min-width: 768px) {
  .seccion--alternating .seccion__figura {
    display: grid;
    grid-template-columns: 1fr 1fr;
    align-items: center;
    gap: var(--space-8);
  }

  .seccion--alternating .seccion__item:nth-child(even) .seccion__abrir {
    order: 2;
  }

  .seccion--alternating .seccion__leyenda {
    margin-top: 0;
    font: var(--text-body);
    color: var(--text);
  }
}

@media (prefers-reduced-motion: reduce) {
  .seccion__imagen {
    transition: none;
  }

  .seccion__abrir:hover .seccion__imagen {
    transform: none;
  }
}
</style>
