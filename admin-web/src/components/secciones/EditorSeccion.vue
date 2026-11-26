<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Textarea from 'primevue/textarea'
import ToggleSwitch from 'primevue/toggleswitch'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ModificadoPor from '@/components/comunes/ModificadoPor.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import type { Dimensiones } from '@/components/comunes/imagenes'
import ImagenesSeccion from './ImagenesSeccion.vue'
import {
  AVISO_OCULTA_SIN_IMAGENES,
  DISENOS,
  LIMITES_SECCION,
  nombreSeccion,
  type DisenoSeccion,
  type ImagenSeccion,
  type Seccion,
} from './tipos'

/**
 * ADM-016: editor de una sección (API-021): título y texto opcionales, diseño con selector visual
 * (uno por cada `SectionLayout`) y visibilidad. Sin `id` crea la sección (POST /sections) y, ya
 * creada, sigue en el editor para agregarle imágenes (ADM-017). "Mostrar en el sitio" se
 * deshabilita, con la explicación, mientras la sección no tenga imágenes (RN-11). Los 409 se
 * muestran con el mensaje de la API.
 */
const props = defineProps<{
  id?: string
  /** Lector de dimensiones de la imagen (para pruebas). */
  leerDimensiones?: (archivo: Blob) => Promise<Dimensiones>
}>()

const emit = defineEmits<{
  volver: []
  /** La sección nueva ya existe: el padre pasa su `id`. */
  creada: [seccion: Seccion]
}>()

const form = useErroresFormulario()
const seccion = ref<Seccion>()
const datos = ref({ title: '', description: '', layout: 'grid' as DisenoSeccion, isVisible: false })
const cargando = ref(false)
const guardando = ref(false)
const exito = ref('')
const aviso = ref('')

const sinImagenes = computed(() => (seccion.value?.images.length ?? 0) === 0)

async function cargar(id: string) {
  cargando.value = true
  form.limpiar()
  try {
    restablecer(await api<Seccion>(`/sections/${id}`))
  } catch (e) {
    form.capturar(e)
  } finally {
    cargando.value = false
  }
}

onMounted(() => {
  if (props.id) void cargar(props.id)
})

// Tras crearla, el padre pasa el id de la sección que ya tenemos: no hace falta pedirla otra vez.
watch(
  () => props.id,
  (id) => {
    if (id && id !== seccion.value?.id) void cargar(id)
  },
)

function restablecer(s: Seccion) {
  seccion.value = s
  datos.value = {
    title: s.title ?? '',
    description: s.description ?? '',
    layout: s.layout,
    isVisible: s.isVisible,
  }
}

function validarLocal(): boolean {
  form.limpiar()
  if (datos.value.title.trim().length > LIMITES_SECCION.title)
    form.fijar('title', `Máximo ${LIMITES_SECCION.title} caracteres.`)
  if (datos.value.description.trim().length > LIMITES_SECCION.description)
    form.fijar('description', `Máximo ${LIMITES_SECCION.description} caracteres.`)
  return !form.hayErrores.value
}

async function guardar() {
  exito.value = ''
  aviso.value = ''
  if (!validarLocal()) return
  guardando.value = true
  const body = {
    title: datos.value.title.trim() || null,
    description: datos.value.description.trim() || null,
    layout: datos.value.layout,
    isVisible: datos.value.isVisible && !sinImagenes.value,
  }
  try {
    const nueva = !seccion.value
    const r = nueva
      ? await api<Seccion>('/sections', { method: 'POST', body })
      : await api<Seccion>(`/sections/${seccion.value!.id}`, { method: 'PUT', body })
    restablecer(r)
    exito.value = nueva
      ? 'Creamos la sección. Ahora agrégale imágenes para poder mostrarla.'
      : 'Guardamos la sección. El sitio público la mostrará en unos minutos.'
    if (r.avisos.includes(AVISO_OCULTA_SIN_IMAGENES))
      aviso.value = 'La sección se guardó oculta porque aún no tiene imágenes.'
    if (nueva) emit('creada', r)
  } catch (e) {
    form.capturar(e)
  } finally {
    guardando.value = false
  }
}

/** Respuesta completa de la API tras subir, borrar u ordenar imágenes. */
function alCambiarSeccion(s: Seccion) {
  const actual = seccion.value
  // Solo cambian las imágenes y lo que la API decidió; lo que el usuario está escribiendo se conserva.
  seccion.value = s
  if (actual?.isVisible && !s.isVisible) datos.value.isVisible = false
}

function alCambiarImagenes(imagenes: ImagenSeccion[]) {
  if (seccion.value) seccion.value = { ...seccion.value, images: imagenes }
}

const titulo = computed(() =>
  seccion.value ? `Editar ${nombreSeccion(seccion.value)}` : 'Nueva sección',
)

const etiquetas = {
  title: 'Título',
  description: 'Texto',
  layout: 'Diseño',
  isVisible: 'Mostrar en el sitio',
}
</script>

<template>
  <div class="editor-seccion">
    <header class="editor-seccion__encabezado">
      <Button
        label="Volver a secciones"
        icon="pi pi-arrow-left"
        text
        data-testid="volver"
        @click="emit('volver')"
      />
      <h1>{{ titulo }}</h1>
      <ModificadoPor :modificado="seccion?.modificado" />
    </header>

    <ResumenErrores
      :errores="form.resumen.value"
      :general="form.general.value"
      :reintentar="form.reintentar.value"
      :etiquetas="etiquetas"
    />
    <Message v-if="exito" severity="success" data-testid="exito">{{ exito }}</Message>
    <Message v-if="aviso" severity="warn" data-testid="aviso">{{ aviso }}</Message>

    <p v-if="cargando">Cargando…</p>

    <template v-else-if="!props.id || seccion">
      <form class="editor-seccion__form" novalidate @submit.prevent="guardar">
        <div class="campo">
          <label for="campo-title">Título (opcional)</label>
          <InputText
            id="campo-title"
            v-model="datos.title"
            :invalid="!!form.de('title')"
            :maxlength="LIMITES_SECCION.title"
            aria-describedby="contador-title"
            data-testid="titulo"
          />
          <small id="contador-title" class="texto-secundario"
            >{{ datos.title.length }}/{{ LIMITES_SECCION.title }}</small
          >
          <small v-if="form.de('title')" class="campo__error" data-testid="error-titulo">{{
            form.de('title')
          }}</small>
        </div>

        <div class="campo">
          <label for="campo-description">Texto (opcional)</label>
          <Textarea
            id="campo-description"
            v-model="datos.description"
            :invalid="!!form.de('description')"
            :maxlength="LIMITES_SECCION.description"
            rows="4"
            auto-resize
            aria-describedby="contador-description"
            data-testid="texto"
          />
          <small id="contador-description" class="texto-secundario"
            >{{ datos.description.length }}/{{ LIMITES_SECCION.description }}</small
          >
          <small v-if="form.de('description')" class="campo__error" data-testid="error-texto">{{
            form.de('description')
          }}</small>
        </div>

        <fieldset id="campo-layout" class="disenos" data-testid="disenos">
          <legend>Diseño</legend>
          <label
            v-for="d in DISENOS"
            :key="d.valor"
            class="diseno"
            :class="{ 'diseno--elegido': datos.layout === d.valor }"
            :data-testid="`diseno-${d.valor}`"
          >
            <input
              v-model="datos.layout"
              type="radio"
              name="diseno"
              :value="d.valor"
              class="diseno__radio"
            />
            <span
              class="diseno__miniatura"
              :class="`diseno__miniatura--${d.valor}`"
              aria-hidden="true"
            >
              <span v-for="n in 3" :key="n" class="diseno__bloque" />
            </span>
            <span class="diseno__nombre"
              ><i :class="d.icono" aria-hidden="true" /> {{ d.nombre }}</span
            >
            <small class="texto-secundario">{{ d.descripcion }}</small>
          </label>
          <small v-if="form.de('layout')" class="campo__error">{{ form.de('layout') }}</small>
        </fieldset>

        <div class="campo">
          <div class="editor-seccion__visible">
            <label for="campo-isVisible">Mostrar en el sitio</label>
            <ToggleSwitch
              v-model="datos.isVisible"
              input-id="campo-isVisible"
              :disabled="sinImagenes"
              :pt="{
                input: { 'aria-describedby': sinImagenes ? 'explicacion-visible' : undefined },
              }"
              data-testid="mostrar"
            />
          </div>
          <small
            v-if="sinImagenes"
            id="explicacion-visible"
            class="texto-secundario"
            data-testid="explicacion-mostrar"
            >Agrega al menos una imagen para poder mostrar la sección. Una sección sin imágenes
            siempre queda oculta.</small
          >
        </div>

        <div class="editor-seccion__botones">
          <Button
            type="submit"
            :label="seccion ? 'Guardar sección' : 'Crear sección'"
            icon="pi pi-check"
            :loading="guardando"
            data-testid="guardar"
          />
        </div>
      </form>

      <ImagenesSeccion
        v-if="seccion"
        :seccion-id="seccion.id"
        :imagenes="seccion.images"
        :leer-dimensiones="props.leerDimensiones"
        @seccion="alCambiarSeccion"
        @imagenes="alCambiarImagenes"
      />
      <p v-else class="texto-secundario" data-testid="imagenes-despues">
        Podrás agregar imágenes en cuanto crees la sección.
      </p>
    </template>
  </div>
</template>

<style scoped>
.editor-seccion {
  display: grid;
  gap: 1rem;
}

.editor-seccion__encabezado {
  display: grid;
  gap: 0.25rem;
  justify-items: start;
}

.editor-seccion__form {
  display: grid;
  gap: 1rem;
  max-width: 48rem;
}

.campo {
  display: grid;
  gap: 0.25rem;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}

.disenos {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(10rem, 1fr));
  gap: 0.75rem;
  margin: 0;
  padding: 0;
  border: 0;
}

.disenos legend {
  margin-bottom: 0.5rem;
  font-weight: 600;
}

.diseno {
  display: grid;
  gap: 0.375rem;
  padding: 0.75rem;
  border: 2px solid var(--p-content-border-color);
  border-radius: 0.75rem;
  cursor: pointer;
}

.diseno--elegido {
  border-color: var(--primary);
  background: var(--primary-soft);
}

.diseno:has(.diseno__radio:focus-visible) {
  outline: 2px solid var(--primary);
  outline-offset: 2px;
}

.diseno__radio {
  position: absolute;
  opacity: 0;
  width: 1px;
  height: 1px;
}

.diseno__nombre {
  font-weight: 600;
}

/* Miniaturas dibujadas con bloques: cada una imita cómo se ve el diseño en el sitio. */
.diseno__miniatura {
  display: grid;
  gap: 0.25rem;
  height: 4rem;
}

.diseno__bloque {
  border-radius: 0.25rem;
  background: var(--p-text-muted-color);
  opacity: 0.35;
}

.diseno__miniatura--grid {
  grid-template-columns: repeat(3, 1fr);
}

.diseno__miniatura--carousel {
  grid-template-columns: 0.5fr 3fr 0.5fr;
}

.diseno__miniatura--alternating {
  grid-template-columns: repeat(2, 1fr);
  grid-template-rows: repeat(2, 1fr);
}

/* Fila 1: imagen a la izquierda y texto (bloque tenue); fila 2: imagen a la derecha. */
.diseno__miniatura--alternating .diseno__bloque:nth-child(2) {
  opacity: 0.15;
}

.diseno__miniatura--alternating .diseno__bloque:nth-child(3) {
  grid-column: 2;
  grid-row: 2;
}

.editor-seccion__visible {
  display: flex;
  align-items: center;
  gap: 1rem;
}

.editor-seccion__botones {
  display: flex;
  gap: 0.5rem;
}
</style>
