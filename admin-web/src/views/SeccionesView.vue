<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import Tag from 'primevue/tag'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ConfirmarAccion from '@/components/comunes/ConfirmarAccion.vue'
import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import { urlVariante, type Dimensiones } from '@/components/comunes/imagenes'
import EditorSeccion from '@/components/secciones/EditorSeccion.vue'
import { useOrdenable } from '@/components/secciones/orden'
import { nombreSeccion, type SeccionResumen } from '@/components/secciones/tipos'

/**
 * ADM-015: secciones del sitio público (API-021/022). Lista con miniatura, título, número de
 * imágenes y estado; se ordena arrastrando o con subir/bajar (PUT /sections/order con la lista
 * completa; si la API lo rechaza, vuelve el orden anterior). Eliminar pide confirmación y borra
 * la sección con sus imágenes. Editar abre el editor (ADM-016) con sus imágenes (ADM-017).
 */
const props = defineProps<{
  /** Lector de dimensiones de la imagen (para pruebas). */
  leerDimensiones?: (archivo: Blob) => Promise<Dimensiones>
}>()

const secciones = ref<SeccionResumen[]>([])
const cargando = ref(true)
const lista = useErroresFormulario()
const contenedor = ref<HTMLElement>()

/** `undefined`: se ve la lista; `null`: sección nueva; texto: id de la sección que se edita. */
const editando = ref<string | null>()

async function cargar() {
  cargando.value = true
  lista.limpiar()
  try {
    secciones.value = await api<SeccionResumen[]>('/sections')
  } catch (e) {
    lista.capturar(e)
  } finally {
    cargando.value = false
  }
}

onMounted(cargar)

function abrir(id: string | null) {
  lista.limpiar()
  editando.value = id
}

async function volver() {
  editando.value = undefined
  await cargar()
}

// ---- Orden
const orden = useOrdenable({
  lista: secciones,
  id: (s) => s.id,
  nombre: nombreSeccion,
  contenedor,
  guardar: async (nuevas) => {
    lista.limpiar()
    secciones.value = await api<SeccionResumen[]>('/sections/order', {
      method: 'PUT',
      body: { ids: nuevas.map((s) => s.id) },
    })
  },
  alFallar: (e) => lista.capturar(e),
})

// ---- Eliminar
const confirmar = ref(false)
const porEliminar = ref<SeccionResumen>()
const eliminando = ref(false)

function pedirEliminar(seccion: SeccionResumen) {
  porEliminar.value = seccion
  confirmar.value = true
}

const tituloEliminar = computed(() => {
  const s = porEliminar.value
  if (!s) return ''
  const imagenes = s.imageCount === 1 ? 'su 1 imagen' : `sus ${s.imageCount} imágenes`
  return `¿Eliminar la sección ${nombreSeccion(s)} y ${imagenes}?`
})

async function eliminar() {
  if (!porEliminar.value) return
  eliminando.value = true
  lista.limpiar()
  try {
    await api(`/sections/${porEliminar.value.id}`, { method: 'DELETE' })
    confirmar.value = false
    await cargar()
  } catch (e) {
    confirmar.value = false
    lista.capturar(e)
  } finally {
    eliminando.value = false
  }
}

const textoImagenes = (n: number) => (n === 1 ? '1 imagen' : `${n} imágenes`)
</script>

<template>
  <section class="vista secciones">
    <EditorSeccion
      v-if="editando !== undefined"
      :id="editando ?? undefined"
      :leer-dimensiones="props.leerDimensiones"
      @volver="volver"
      @creada="(s) => (editando = s.id)"
    />

    <template v-else>
      <header class="secciones__encabezado">
        <div>
          <h1>Secciones</h1>
          <p class="texto-secundario">
            Bloques de imágenes y texto que se muestran en la página de inicio, en este orden.
          </p>
        </div>
        <Button
          label="Nueva sección"
          icon="pi pi-plus"
          data-testid="nueva-seccion"
          @click="abrir(null)"
        />
      </header>

      <ResumenErrores
        :errores="lista.resumen.value"
        :general="lista.general.value"
        :reintentar="lista.reintentar.value ? cargar : undefined"
        :etiquetas="{ ids: 'Orden' }"
      />

      <p class="solo-lectores" aria-live="polite" data-testid="anuncio-orden">
        {{ orden.anuncio.value }}
      </p>

      <p v-if="cargando">Cargando…</p>
      <EstadoVacio
        v-else-if="secciones.length === 0"
        titulo="Aún no hay secciones"
        descripcion="Crea una sección y agrégale imágenes para mostrarla en el sitio."
        icono="pi-th-large"
      />
      <ol v-else ref="contenedor" class="secciones__lista" data-testid="lista-secciones">
        <li
          v-for="(s, i) in secciones"
          :key="s.id"
          class="secciones__item"
          :class="{
            'secciones__item--arrastrado': orden.arrastrado.value === i,
            'secciones__item--destino': orden.destino.value === i && orden.arrastrado.value !== i,
          }"
          draggable="true"
          :data-testid="`seccion-${s.id}`"
          @dragstart="orden.alIniciar(i, $event)"
          @dragover="orden.alPasar(i, $event)"
          @drop.prevent="orden.alSoltar(i)"
          @dragend="orden.alTerminar()"
        >
          <i class="pi pi-bars secciones__asa" aria-hidden="true" title="Arrastrar para ordenar" />
          <img
            v-if="s.thumbnailKey"
            :src="urlVariante(s.thumbnailKey, 400)"
            alt=""
            class="secciones__miniatura"
            data-testid="miniatura"
          />
          <span v-else class="secciones__miniatura secciones__miniatura--vacia" aria-hidden="true">
            <i class="pi pi-image" />
          </span>
          <div class="secciones__datos">
            <strong data-testid="titulo">{{ nombreSeccion(s) }}</strong>
            <span class="texto-secundario" data-testid="conteo">{{
              textoImagenes(s.imageCount)
            }}</span>
          </div>
          <Tag
            :value="s.isVisible ? 'Visible' : 'Oculta'"
            :severity="s.isVisible ? 'success' : 'secondary'"
            data-testid="estado"
          />
          <div class="secciones__acciones">
            <Button
              icon="pi pi-arrow-up"
              text
              rounded
              :aria-label="`Subir ${nombreSeccion(s)}`"
              :disabled="i === 0"
              :data-orden-id="s.id"
              data-orden="subir"
              @click="orden.mover(i, -1)"
            />
            <Button
              icon="pi pi-arrow-down"
              text
              rounded
              :aria-label="`Bajar ${nombreSeccion(s)}`"
              :disabled="i === secciones.length - 1"
              :data-orden-id="s.id"
              data-orden="bajar"
              @click="orden.mover(i, 1)"
            />
            <Button
              icon="pi pi-pencil"
              text
              rounded
              :aria-label="`Editar ${nombreSeccion(s)}`"
              @click="abrir(s.id)"
            />
            <Button
              icon="pi pi-trash"
              text
              rounded
              severity="danger"
              :aria-label="`Eliminar ${nombreSeccion(s)}`"
              @click="pedirEliminar(s)"
            />
          </div>
        </li>
      </ol>
    </template>

    <ConfirmarAccion
      v-model:visible="confirmar"
      :titulo="tituloEliminar"
      mensaje="Dejará de mostrarse en el sitio público. Esta acción no se puede deshacer."
      accion="Eliminar sección"
      :procesando="eliminando"
      @confirmar="eliminar"
    />
  </section>
</template>

<style scoped>
.secciones__encabezado {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
  flex-wrap: wrap;
  margin-bottom: 1rem;
}

.secciones__lista {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: 0.5rem;
}

.secciones__item {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  flex-wrap: wrap;
  padding: 0.5rem 0.75rem;
  border: 1px solid var(--p-content-border-color);
  border-radius: 0.75rem;
  background: var(--p-content-background);
}

.secciones__item--arrastrado {
  opacity: 0.5;
}

.secciones__item--destino {
  border-color: var(--primary);
  box-shadow: 0 0 0 2px var(--primary-soft);
}

.secciones__asa {
  cursor: grab;
  color: var(--p-text-muted-color);
}

.secciones__miniatura {
  width: 4.5rem;
  height: 3rem;
  object-fit: cover;
  border-radius: 0.375rem;
}

.secciones__miniatura--vacia {
  display: grid;
  place-items: center;
  background: var(--p-content-hover-background, #f1f1f1);
  color: var(--p-text-muted-color);
}

.secciones__datos {
  display: grid;
  flex: 1 1 10rem;
  min-width: 0;
  overflow-wrap: anywhere;
}

.secciones__acciones {
  display: flex;
  align-items: center;
  gap: 0.125rem;
}

.solo-lectores {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip: rect(0 0 0 0);
  white-space: nowrap;
}
</style>
