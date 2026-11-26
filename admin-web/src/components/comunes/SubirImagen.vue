<script setup lang="ts">
import { computed, ref, useId } from 'vue'
import Button from 'primevue/button'
import Message from 'primevue/message'
import ProgressBar from 'primevue/progressbar'

import { API_BASE, COOKIE_XSRF, HEADER_XSRF, MENSAJE_SIN_CONEXION } from '@/api/http'
import {
  aceptarPorUso,
  ANCHO_MINIMO,
  describirFormatos,
  describirTamano,
  validarImagen,
  type Dimensiones,
  type UsoImagen,
} from './imagenes'

/**
 * Subida de una imagen (ADM-013): elegir o arrastrar y soltar, validación previa en el navegador
 * (formato real, peso máximo y ancho mínimo por uso) y barra de progreso. Un archivo inválido no
 * llega a la API. Envía multipart con el campo `archivo` y los `campos` extra a `ruta` (bajo
 * /api/admin). ADM-041: admite `metodo` PUT (hero, logo) y reparte los errores por campo de la API:
 * el de `archivo` se muestra aquí; los demás (p. ej. `alt`) se emiten para mostrarlos junto a su campo.
 */
const props = withDefaults(
  defineProps<{
    uso: UsoImagen
    /** Ruta de la API, p. ej. `/imagenes/validar` o `/sections/{id}/images`. */
    ruta: string
    metodo?: 'POST' | 'PUT'
    campos?: Record<string, string>
    etiqueta?: string
    /** Se llama con el archivo ya validado; si devuelve `false`, no se sube (p. ej. falta el alt). */
    antesDeSubir?: () => boolean
    /** Lector de dimensiones (para pruebas). */
    leerDimensiones?: (archivo: Blob) => Promise<Dimensiones>
  }>(),
  {
    metodo: 'POST',
    campos: () => ({}),
    etiqueta: 'Imagen',
    antesDeSubir: undefined,
    leerDimensiones: undefined,
  },
)

const emit = defineEmits<{
  subida: [respuesta: unknown]
  /** `campos`: errores por campo del 400 de la API (`{ alt: ['…'] }`), si los hubo. */
  error: [mensaje: string, campos?: Record<string, string[]>]
}>()

const id = useId()
const error = ref('')
const progreso = ref<number>()
const arrastrando = ref(false)
const input = ref<HTMLInputElement>()

const ayuda = computed(() => {
  const base = `${describirFormatos(props.uso)}, hasta ${describirTamano(props.uso)} y al menos ${ANCHO_MINIMO[props.uso]} px de ancho`
  return props.uso === 'logo' ? `${base} (un SVG puede medir lo que sea).` : `${base}.`
})

async function elegir(archivo: File | undefined) {
  error.value = ''
  if (!archivo) return
  const resultado = await validarImagen(archivo, props.uso, props.leerDimensiones)
  if (!resultado.ok) {
    fallar(resultado.error)
    return
  }
  if (props.antesDeSubir && !props.antesDeSubir()) return
  subir(archivo)
}

function fallar(mensaje: string, campos?: Record<string, string[]>) {
  error.value = mensaje
  progreso.value = undefined
  emit('error', mensaje, campos)
}

/** Mensaje del archivo: `detail` (API-016/020) o `errors.archivo` (API-069); si no, vacío. */
function mensajeDelArchivo(cuerpo: Record<string, unknown>): string {
  const errores = cuerpo.errors as Record<string, string[]> | undefined
  return (cuerpo.detail as string | undefined) ?? errores?.archivo?.[0] ?? ''
}

function subir(archivo: File) {
  const datos = new FormData()
  datos.append('archivo', archivo)
  for (const [k, v] of Object.entries(props.campos)) datos.append(k, v)

  const xhr = new XMLHttpRequest()
  xhr.open(props.metodo, `${API_BASE}${props.ruta}`)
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
      const campos = cuerpo.errors as Record<string, string[]> | undefined
      const otros = Object.keys(campos ?? {}).some((c) => c !== 'archivo')
      const mensaje = mensajeDelArchivo(cuerpo)
      // Si solo falló otro campo (p. ej. alt), el mensaje va junto a ese campo, no aquí.
      fallar(mensaje || (otros ? '' : 'No se pudo subir la imagen.'), campos)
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
  const campo = e.target as HTMLInputElement
  const archivo = campo.files?.[0]
  // Se limpia para que volver a elegir el mismo archivo (p. ej. tras corregir el alt) lo suba.
  campo.value = ''
  void elegir(archivo)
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
    <p class="texto-secundario">Arrastra una imagen aquí o elígela. {{ ayuda }}</p>
    <input
      :id="id"
      ref="input"
      type="file"
      :accept="aceptarPorUso(uso)"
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
