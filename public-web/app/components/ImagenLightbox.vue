<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import { X } from 'lucide-vue-next'
import ImagenResponsiva from './ImagenResponsiva.vue'

/**
 * Lightbox (PUB-005): muestra una imagen grande en un `<dialog>` modal nativo (atrapa el foco,
 * cierra con Escape y devuelve el foco a quien lo abrió). La leyenda va en `<figcaption>` y el
 * diálogo se nombra con ella o, si no hay, con el texto alternativo.
 */
const props = defineProps<{
  clave: string
  alt: string
  origen: string
  leyenda?: string
  ancho?: number
  alto?: number
}>()

const abierto = defineModel<boolean>('abierto', { required: true })
const dialogo = ref<HTMLDialogElement>()

watch(abierto, async (valor) => {
  await nextTick()
  const d = dialogo.value
  if (!d) return
  if (valor && !d.open) d.showModal?.()
  if (!valor && d.open) d.close?.()
})

function cerrarSiFondo(e: MouseEvent) {
  if (e.target === dialogo.value) abierto.value = false
}
</script>

<template>
  <dialog
    ref="dialogo"
    class="lightbox"
    :aria-label="props.leyenda || props.alt"
    data-testid="lightbox"
    @close="abierto = false"
    @click="cerrarSiFondo"
  >
    <figure class="lightbox__figura">
      <ImagenResponsiva :clave="clave" :alt="alt" :origen="origen" :ancho="ancho" :alto="alto" sizes="90vw" prioridad />
      <figcaption v-if="leyenda" class="lightbox__leyenda">{{ leyenda }}</figcaption>
    </figure>
    <button type="button" class="lightbox__cerrar" aria-label="Cerrar imagen" @click="abierto = false">
      <X :size="24" aria-hidden="true" />
    </button>
  </dialog>
</template>

<style scoped>
.lightbox {
  max-width: min(92vw, 1600px);
  max-height: 92vh;
  padding: 0;
  border: 0;
  border-radius: var(--radius-lg, 0.75rem);
  background: #111;
  color: #fff;
}

.lightbox::backdrop {
  background: rgb(0 0 0 / 0.8);
}

.lightbox__figura {
  margin: 0;
}

.lightbox__leyenda {
  padding: 0.75rem 1rem;
}

.lightbox__cerrar {
  position: absolute;
  top: 0.5rem;
  right: 0.5rem;
  min-width: 44px;
  min-height: 44px;
  border: 0;
  border-radius: 999px;
  background: rgb(0 0 0 / 0.6);
  color: #fff;
  cursor: pointer;
}
</style>
