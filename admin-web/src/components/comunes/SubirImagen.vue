<script setup lang="ts">
import { ref, useId } from 'vue'
import Button from 'primevue/button'
import Message from 'primevue/message'
import ProgressBar from 'primevue/progressbar'

import { API_BASE, COOKIE_XSRF, HEADER_XSRF, MENSAJE_SIN_CONEXION } from '@/api/http'
import { ANCHO_MINIMO, validarImagen, type Dimensiones, type UsoImagen } from './imagenes'

/**
 * Subida de una imagen (ADM-013): elegir o arrastrar y soltar, validación previa en el navegador
 * (formato real, ≤ 5 MB, ancho mínimo por uso) y barra de progreso. Un archivo inválido no llega
 * a la API. Envía multipart con el campo `archivo` y los `campos` extra a `ruta` (bajo /api/admin).
 */
const props = withDefaults(
  defineProps<{
    uso: UsoImagen
    /** Ruta de la API, p. ej. `/imagenes/validar` o `/sections/{id}/images`. */
    ruta: string
    campos?: Record<string, string>
    etiqueta?: string
    /** Lector de dimensiones (para pruebas). */
    leerDimensiones?: (archivo: Blob) => Promise<Dimensiones>
  }>(),
  { campos: () => ({}), etiqueta: 'Imagen', leerDimensiones: undefined },
)

const emit = defineEmits<{ subida: [respuesta: unknown]; error: [mensaje: string] }>()

const id = useId()
const error = ref('')
const progreso = ref<number>()
const arrastrando = ref(false)
const input = ref<HTMLInputElement>()

async function elegir(archivo: File | undefined) {
  error.value = ''
  if (!archivo) return
  const resultado = await validarImagen(archivo, props.uso, props.leerDimensiones)
  if (!resultado.ok) {
    fallar(resultado.error)
    return
  }
  subir(archivo)
}

function fallar(mensaje: string) {
  error.value = mensaje
  progreso.value = undefined
  emit('error', mensaje)
}

function subir(archivo: File) {
  const datos = new FormData()
  datos.append('archivo', archivo)
  for (const [k, v] of Object.entries(props.campos)) datos.append(k, v)

  const xhr = new XMLHttpRequest()
  xhr.open('POST', `${API_BASE}${props.ruta}`)
  xhr.withCredentials = true
  const xsrf = document.cookie.split('; ').find((c) => c.startsWith(`${COOKIE_XSRF}=`))
  if (xsrf)
    xhr.setRequestHeader(HEADER_XSRF, decodeURIComponent(xsrf.slice(COOKIE_XSRF.length + 1)))
  xhr.upload.onprogress = (e) => {
    if (e.lengthComputable) progreso.value = Math.round((e.loaded / e.total) * 100)
  }
  xhr.onload = () => {
    let cuerpo: Record<string, unknown> = {}
    try {
      cuerpo = xhr.responseText ? JSON.parse(xhr.responseText) : {}
    } catch {
      /* respuesta sin JSON */
    }
    if (xhr.status >= 200 && xhr.status < 300) {
      progreso.value = 100
      emit('subida', cuerpo)
    } else {
      fallar((cuerpo.detail as string) ?? 'No se pudo subir la imagen.')
    }
  }
  xhr.onerror = () => fallar(MENSAJE_SIN_CONEXION)
  progreso.value = 0
  xhr.send(datos)
}

function alSoltar(e: DragEvent) {
  arrastrando.value = false
  void elegir(e.dataTransfer?.files?.[0])
}

function alCambiar(e: Event) {
  void elegir((e.target as HTMLInputElement).files?.[0])
}
</script>

<template>
  <div
    class="subir"
    :class="{ 'subir--arrastrando': arrastrando }"
    data-testid="zona-subida"
    @dragover.prevent="arrastrando = true"
    @dragleave="arrastrando = false"
    @drop.prevent="alSoltar"
  >
    <label :for="id" class="subir__etiqueta">{{ etiqueta }}</label>
    <p class="texto-secundario">
      Arrastra una imagen aquí o elígela. JPG, PNG o WebP, hasta 5 MB y al menos
      {{ ANCHO_MINIMO[uso] }} px de ancho.
    </p>
    <input
      :id="id"
      ref="input"
      type="file"
      accept="image/jpeg,image/png,image/webp"
      class="subir__input"
      data-testid="archivo"
      @change="alCambiar"
    />
    <Button
      type="button"
      label="Elegir imagen"
      icon="pi pi-upload"
      severity="secondary"
      @click="input?.click()"
    />
    <ProgressBar
      v-if="progreso !== undefined"
      :value="progreso"
      class="subir__progreso"
      aria-label="Progreso de subida"
    />
    <Message v-if="error" severity="error" role="alert" data-testid="error-imagen">{{
      error
    }}</Message>
  </div>
</template>

<style scoped>
.subir {
  display: grid;
  gap: 0.5rem;
  justify-items: start;
  padding: 1rem;
  border: 2px dashed var(--p-content-border-color);
  border-radius: 0.75rem;
}

.subir--arrastrando {
  border-color: var(--primary);
  background: var(--primary-soft);
}

.subir__etiqueta {
  font-weight: 600;
}

.subir__input {
  position: absolute;
  width: 1px;
  height: 1px;
  opacity: 0;
}

.subir__progreso {
  width: 100%;
}
</style>
