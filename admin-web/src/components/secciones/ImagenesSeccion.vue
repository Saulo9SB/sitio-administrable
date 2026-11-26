<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import ProgressBar from 'primevue/progressbar'
import Textarea from 'primevue/textarea'

import { api, ApiError } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ConfirmarAccion from '@/components/comunes/ConfirmarAccion.vue'
import SubirImagen from '@/components/comunes/SubirImagen.vue'
import {
  aceptarPorUso,
  ANCHO_MINIMO,
  describirFormatos,
  describirTamano,
  urlVariante,
  validarImagen,
  type Dimensiones,
} from '@/components/comunes/imagenes'
import { useOrdenable } from './orden'
import {
  errorAlt,
  errorLeyenda,
  LIMITES_SECCION,
  type ImagenSeccion,
  type ImagenSeccionEliminada,
  type Seccion,
} from './tipos'

/**
 * ADM-017: imágenes de una sección (API-024/025).
 * - Subida múltiple: cada imagen se valida en el navegador (ADM-013) y exige su texto alternativo
 *   (5–150) antes de subir; la leyenda es opcional (≤ 300). Se envía UNA petición
 *   `POST /sections/{id}/images` por imagen (campo `archivos` + `alt[0]` + `leyenda[0]`), en
 *   secuencia, para que una que falle no cancele las demás; cada una muestra su resultado.
 * - Editar alt y leyenda (PUT /section-images/{id}); reemplazar el archivo
 *   (PUT /section-images/{id}/file, conserva alt, leyenda y orden); eliminar con confirmación
 *   (si era la última de una sección visible, la API la oculta y aquí se muestra su aviso).
 * - Ordenar arrastrando o con subir/bajar (PUT /sections/{id}/images/order con la lista completa).
 */
const props = defineProps<{
  seccionId: string
  imagenes: ImagenSeccion[]
  /** Lector de dimensiones de la imagen (para pruebas). */
  leerDimensiones?: (archivo: Blob) => Promise<Dimensiones>
}>()

const emit = defineEmits<{
  /** Respuesta completa de la API (subir, eliminar, ordenar). */
  seccion: [seccion: Seccion]
  /** Lista con una imagen cambiada (textos o archivo). */
  imagenes: [imagenes: ImagenSeccion[]]
}>()

const errores = useErroresFormulario()
const aviso = ref('')

// ---- Imágenes ya subidas: orden
const lista = ref<ImagenSeccion[]>([...props.imagenes])
const contenedor = ref<HTMLElement>()

const orden = useOrdenable({
  lista,
  id: (i) => i.id,
  nombre: (i) => `La imagen "${i.altText}"`,
  contenedor,
  guardar: async (nuevas) => {
    errores.limpiar()
    emit(
      'seccion',
      await api<Seccion>(`/sections/${props.seccionId}/images/order`, {
        method: 'PUT',
        body: { ids: nuevas.map((i) => i.id) },
      }),
    )
  },
  alFallar: (e) => errores.capturar(e),
})

// ---- Imágenes ya subidas: textos
interface Textos {
  alt: string
  leyenda: string
}
interface ErroresTextos {
  alt?: string
  leyenda?: string
  general?: string
}
const textos = ref<Record<string, Textos>>({})
const erroresTextos = ref<Record<string, ErroresTextos>>({})
const guardandoTextos = ref<string>()
const textosGuardados = ref<string>()

function textosDe(i: ImagenSeccion): Textos {
  return { alt: i.altText, leyenda: i.caption ?? '' }
}

watch(
  () => props.imagenes,
  (imagenes) => {
    lista.value = [...imagenes]
    // Lo que el usuario está editando se conserva; las imágenes nuevas toman sus textos.
    const nuevos: Record<string, Textos> = {}
    for (const i of imagenes) nuevos[i.id] = textos.value[i.id] ?? textosDe(i)
    textos.value = nuevos
  },
  { immediate: true },
)

async function guardarTextos(imagen: ImagenSeccion) {
  const t = textos.value[imagen.id]!
  const locales: ErroresTextos = { alt: errorAlt(t.alt), leyenda: errorLeyenda(t.leyenda) }
  textosGuardados.value = undefined
  erroresTextos.value = { ...erroresTextos.value, [imagen.id]: locales }
  if (locales.alt || locales.leyenda) return
  guardandoTextos.value = imagen.id
  try {
    const r = await api<ImagenSeccion>(`/section-images/${imagen.id}`, {
      method: 'PUT',
      body: { alt: t.alt.trim(), leyenda: t.leyenda.trim() || null },
    })
    textos.value = { ...textos.value, [imagen.id]: textosDe(r) }
    emit(
      'imagenes',
      lista.value.map((i) => (i.id === r.id ? r : i)),
    )
    textosGuardados.value = imagen.id
  } catch (e) {
    erroresTextos.value = { ...erroresTextos.value, [imagen.id]: erroresDeApi(e, 'alt', 'leyenda') }
  } finally {
    guardandoTextos.value = undefined
  }
}

/** Reparte un error de la API entre los campos de una imagen; lo demás va como mensaje general. */
function erroresDeApi(e: unknown, campoAlt: string, campoLeyenda: string): ErroresTextos {
  if (!(e instanceof ApiError)) return { general: 'No se pudo completar la acción.' }
  const alt = e.campos[campoAlt]?.[0]
  const leyenda = e.campos[campoLeyenda]?.[0]
  const otros = Object.entries(e.campos)
    .filter(([c]) => c !== campoAlt && c !== campoLeyenda)
    .map(([, m]) => m[0])
  const general = otros[0] ?? (alt || leyenda ? undefined : e.message)
  return { alt, leyenda, general }
}

// ---- Reemplazar archivo
const reemplazando = ref<string>()
const reemplazada = ref<string>()

function alternarReemplazo(id: string) {
  reemplazada.value = undefined
  reemplazando.value = reemplazando.value === id ? undefined : id
}

function alReemplazar(respuesta: unknown) {
  const r = respuesta as ImagenSeccion
  // La API conserva alt, leyenda y orden: solo cambian el archivo y sus medidas.
  emit(
    'imagenes',
    lista.value.map((i) =>
      i.id === r.id ? { ...i, imageKey: r.imageKey, width: r.width, height: r.height } : i,
    ),
  )
  reemplazando.value = undefined
  reemplazada.value = r.id
}

// ---- Eliminar
const confirmar = ref(false)
const porEliminar = ref<ImagenSeccion>()
const eliminando = ref(false)

function pedirEliminar(imagen: ImagenSeccion) {
  porEliminar.value = imagen
  confirmar.value = true
}

async function eliminar() {
  if (!porEliminar.value) return
  eliminando.value = true
  errores.limpiar()
  aviso.value = ''
  try {
    const r = await api<ImagenSeccionEliminada>(`/section-images/${porEliminar.value.id}`, {
      method: 'DELETE',
    })
    confirmar.value = false
    if (r.seccionOculta)
      aviso.value =
        r.mensaje ?? 'Era la última imagen de la sección: la sección se ocultó en el sitio.'
    emit('seccion', r.seccion)
  } catch (e) {
    confirmar.value = false
    errores.capturar(e)
  } finally {
    eliminando.value = false
  }
}

// ---- Subida múltiple
type EstadoPendiente = 'invalida' | 'pendiente' | 'subiendo' | 'subida' | 'error'
interface Pendiente {
  clave: number
  archivo: File
  vistaPrevia?: string
  alt: string
  leyenda: string
  estado: EstadoPendiente
  error: string
  errorAlt?: string
  errorLeyenda?: string
}

const pendientes = ref<Pendiente[]>([])
const subiendo = ref(false)
const avance = ref(0)
const resultado = ref<{ severidad: 'success' | 'warn'; texto: string }>()
const arrastrandoArchivos = ref(false)
const inputArchivos = ref<HTMLInputElement>()
let siguienteClave = 1

const porSubir = computed(() =>
  pendientes.value.filter((p) => p.estado === 'pendiente' || p.estado === 'error'),
)
const disponibles = computed(() => LIMITES_SECCION.imagenes - props.imagenes.length)

function vistaPrevia(archivo: File): string | undefined {
  return typeof URL.createObjectURL === 'function' ? URL.createObjectURL(archivo) : undefined
}

function liberar(p: Pendiente) {
  if (p.vistaPrevia && typeof URL.revokeObjectURL === 'function') URL.revokeObjectURL(p.vistaPrevia)
}

async function agregar(archivos: File[]) {
  resultado.value = undefined
  for (const archivo of archivos) {
    const validacion = await validarImagen(archivo, 'seccion', props.leerDimensiones)
    pendientes.value.push({
      clave: siguienteClave++,
      archivo,
      vistaPrevia: validacion.ok ? vistaPrevia(archivo) : undefined,
      alt: '',
      leyenda: '',
      estado: validacion.ok ? 'pendiente' : 'invalida',
      error: validacion.ok ? '' : validacion.error,
    })
  }
}

function quitar(p: Pendiente) {
  liberar(p)
  pendientes.value = pendientes.value.filter((x) => x !== p)
}

function limpiarSubidas() {
  for (const p of pendientes.value) if (p.estado === 'subida' || p.estado === 'invalida') liberar(p)
  pendientes.value = pendientes.value.filter(
    (p) => p.estado !== 'subida' && p.estado !== 'invalida',
  )
  resultado.value = undefined
}

onBeforeUnmount(() => pendientes.value.forEach(liberar))

function alCambiarArchivos(e: Event) {
  const campo = e.target as HTMLInputElement
  const archivos = Array.from(campo.files ?? [])
  campo.value = ''
  void agregar(archivos)
}

function alSoltarArchivos(e: DragEvent) {
  arrastrandoArchivos.value = false
  void agregar(Array.from(e.dataTransfer?.files ?? []))
}

/** Antes de subir: cada imagen necesita su alt y una leyenda dentro del límite. */
function validarPendientes(): boolean {
  let primera: Pendiente | undefined
  for (const p of porSubir.value) {
    p.errorAlt = errorAlt(p.alt)
    p.errorLeyenda = errorLeyenda(p.leyenda)
    if (!primera && (p.errorAlt || p.errorLeyenda)) primera = p
  }
  if (!primera) return true
  resultado.value = {
    severidad: 'warn',
    texto: 'Escribe el texto alternativo de cada imagen antes de subirlas.',
  }
  const objetivo = primera
  void nextTick(() =>
    document
      .getElementById(`${objetivo.errorAlt ? 'alt' : 'leyenda'}-pendiente-${objetivo.clave}`)
      ?.focus(),
  )
  return false
}

async function subirTodas() {
  resultado.value = undefined
  if (porSubir.value.length === 0 || !validarPendientes()) return
  const cola = [...porSubir.value]
  subiendo.value = true
  avance.value = 0
  let subidas = 0
  for (const [n, p] of cola.entries()) {
    p.estado = 'subiendo'
    p.error = ''
    const datos = new FormData()
    datos.append('archivos', p.archivo)
    datos.append('alt[0]', p.alt.trim())
    if (p.leyenda.trim()) datos.append('leyenda[0]', p.leyenda.trim())
    try {
      const r = await api<Seccion>(`/sections/${props.seccionId}/images`, {
        method: 'POST',
        body: datos,
      })
      p.estado = 'subida'
      subidas++
      emit('seccion', r)
    } catch (e) {
      // Una imagen que falla no detiene las demás: su error queda junto a ella.
      const err = erroresDeApi(e, 'alt[0]', 'leyenda[0]')
      p.estado = 'error'
      p.errorAlt = err.alt
      p.errorLeyenda = err.leyenda
      p.error = err.general ?? 'Revisa los textos de esta imagen.'
    }
    avance.value = Math.round(((n + 1) / cola.length) * 100)
  }
  subiendo.value = false
  resultado.value =
    subidas === cola.length
      ? {
          severidad: 'success',
          texto: subidas === 1 ? 'Subimos la imagen.' : `Subimos las ${subidas} imágenes.`,
        }
      : {
          severidad: 'warn',
          texto: `Se subieron ${subidas} de ${cola.length} imágenes. Revisa las que tienen error y vuelve a intentarlo.`,
        }
}

const ESTADO_TEXTO: Record<EstadoPendiente, string> = {
  invalida: 'No se puede subir',
  pendiente: 'Lista para subir',
  subiendo: 'Subiendo…',
  subida: 'Subida',
  error: 'Error',
}
const ayudaArchivos = `${describirFormatos('seccion')}, hasta ${describirTamano('seccion')} y al menos ${ANCHO_MINIMO.seccion} px de ancho.`
</script>

<template>
  <section class="imagenes-seccion" aria-labelledby="titulo-imagenes">
    <h2 id="titulo-imagenes">Imágenes</h2>
    <p class="texto-secundario" data-testid="conteo-imagenes">
      {{ imagenes.length }} de {{ LIMITES_SECCION.imagenes }} imágenes. Se muestran en este orden.
    </p>

    <Message v-if="aviso" severity="warn" data-testid="aviso-oculta">{{ aviso }}</Message>
    <Message
      v-if="errores.general.value"
      severity="error"
      role="alert"
      data-testid="error-imagenes"
    >
      {{ errores.general.value }}
    </Message>
    <Message
      v-for="(e, i) in errores.resumen.value"
      :key="i"
      severity="error"
      role="alert"
      data-testid="error-imagenes"
      >{{ e.mensaje }}</Message
    >
    <p class="solo-lectores" aria-live="polite">{{ orden.anuncio.value }}</p>

    <ol
      v-if="lista.length > 0"
      ref="contenedor"
      class="imagenes-seccion__lista"
      data-testid="lista-imagenes"
    >
      <li
        v-for="(img, i) in lista"
        :key="img.id"
        class="imagen"
        :class="{
          'imagen--arrastrada': orden.arrastrado.value === i,
          'imagen--destino': orden.destino.value === i && orden.arrastrado.value !== i,
        }"
        draggable="true"
        :data-testid="`imagen-${img.id}`"
        @dragstart="orden.alIniciar(i, $event)"
        @dragover="orden.alPasar(i, $event)"
        @drop.prevent="orden.alSoltar(i)"
        @dragend="orden.alTerminar()"
      >
        <div class="imagen__cabecera">
          <i class="pi pi-bars imagen__asa" aria-hidden="true" title="Arrastrar para ordenar" />
          <img :src="urlVariante(img.imageKey, 400)" :alt="img.altText" class="imagen__miniatura" />
          <div class="imagen__acciones">
            <Button
              icon="pi pi-arrow-up"
              text
              rounded
              :aria-label="`Subir imagen ${i + 1}`"
              :disabled="i === 0"
              :data-orden-id="img.id"
              data-orden="subir"
              @click="orden.mover(i, -1)"
            />
            <Button
              icon="pi pi-arrow-down"
              text
              rounded
              :aria-label="`Bajar imagen ${i + 1}`"
              :disabled="i === lista.length - 1"
              :data-orden-id="img.id"
              data-orden="bajar"
              @click="orden.mover(i, 1)"
            />
            <Button
              icon="pi pi-sync"
              text
              rounded
              :aria-label="`Reemplazar archivo de la imagen ${i + 1}`"
              :aria-expanded="reemplazando === img.id"
              data-testid="reemplazar"
              @click="alternarReemplazo(img.id)"
            />
            <Button
              icon="pi pi-trash"
              text
              rounded
              severity="danger"
              :aria-label="`Eliminar imagen ${i + 1}`"
              data-testid="eliminar-imagen"
              @click="pedirEliminar(img)"
            />
          </div>
        </div>

        <form class="imagen__textos" novalidate @submit.prevent="guardarTextos(img)">
          <div class="campo">
            <label :for="`alt-${img.id}`">Texto alternativo</label>
            <InputText
              :id="`alt-${img.id}`"
              v-model="textos[img.id]!.alt"
              :maxlength="LIMITES_SECCION.alt.max"
              :invalid="!!erroresTextos[img.id]?.alt"
              data-testid="alt"
            />
            <small v-if="erroresTextos[img.id]?.alt" class="campo__error" data-testid="error-alt">{{
              erroresTextos[img.id]?.alt
            }}</small>
          </div>
          <div class="campo">
            <label :for="`leyenda-${img.id}`">Leyenda (opcional)</label>
            <Textarea
              :id="`leyenda-${img.id}`"
              v-model="textos[img.id]!.leyenda"
              :maxlength="LIMITES_SECCION.leyenda"
              rows="2"
              :invalid="!!erroresTextos[img.id]?.leyenda"
              data-testid="leyenda"
            />
            <small
              v-if="erroresTextos[img.id]?.leyenda"
              class="campo__error"
              data-testid="error-leyenda"
              >{{ erroresTextos[img.id]?.leyenda }}</small
            >
          </div>
          <small v-if="erroresTextos[img.id]?.general" class="campo__error" role="alert">{{
            erroresTextos[img.id]?.general
          }}</small>
          <div class="imagen__guardar">
            <Button
              type="submit"
              label="Guardar textos"
              size="small"
              severity="secondary"
              :loading="guardandoTextos === img.id"
              data-testid="guardar-textos"
            />
            <small v-if="textosGuardados === img.id" class="texto-secundario" role="status"
              >Textos guardados.</small
            >
          </div>
        </form>

        <SubirImagen
          v-if="reemplazando === img.id"
          uso="seccion"
          :ruta="`/section-images/${img.id}/file`"
          metodo="PUT"
          etiqueta="Nuevo archivo (conserva el texto alternativo y la leyenda)"
          :leer-dimensiones="props.leerDimensiones"
          @subida="alReemplazar"
        />
        <small v-if="reemplazada === img.id" class="texto-secundario" role="status"
          >Reemplazamos el archivo; el texto alternativo y la leyenda no cambiaron.</small
        >
      </li>
    </ol>
    <p v-else class="texto-secundario" data-testid="sin-imagenes">
      Esta sección aún no tiene imágenes.
    </p>

    <div
      class="subida"
      :class="{ 'subida--arrastrando': arrastrandoArchivos }"
      data-testid="zona-subida-multiple"
      @dragover.prevent="arrastrandoArchivos = true"
      @dragleave="arrastrandoArchivos = false"
      @drop.prevent="alSoltarArchivos"
    >
      <label for="archivos-seccion" class="subida__etiqueta">Agregar imágenes</label>
      <p class="texto-secundario">
        Arrastra una o varias imágenes aquí o elígelas. {{ ayudaArchivos }} Puedes agregar
        {{ Math.max(disponibles, 0) }} más.
      </p>
      <input
        id="archivos-seccion"
        ref="inputArchivos"
        type="file"
        multiple
        :accept="aceptarPorUso('seccion')"
        class="subida__input"
        data-testid="archivos"
        @change="alCambiarArchivos"
      />
      <Button
        type="button"
        label="Elegir imágenes"
        icon="pi pi-upload"
        severity="secondary"
        :disabled="subiendo"
        @click="inputArchivos?.click()"
      />
    </div>

    <ul v-if="pendientes.length > 0" class="pendientes" data-testid="pendientes">
      <li
        v-for="p in pendientes"
        :key="p.clave"
        class="pendiente"
        :class="`pendiente--${p.estado}`"
        :data-testid="`pendiente-${p.clave}`"
      >
        <img v-if="p.vistaPrevia" :src="p.vistaPrevia" alt="" class="imagen__miniatura" />
        <div class="pendiente__cuerpo">
          <p class="pendiente__nombre">
            {{ p.archivo.name }} ·
            <span data-testid="estado-pendiente">{{ ESTADO_TEXTO[p.estado] }}</span>
          </p>
          <template v-if="p.estado !== 'invalida' && p.estado !== 'subida'">
            <div class="campo">
              <label :for="`alt-pendiente-${p.clave}`"
                >Texto alternativo <span class="requerido">*</span></label
              >
              <InputText
                :id="`alt-pendiente-${p.clave}`"
                v-model="p.alt"
                :maxlength="LIMITES_SECCION.alt.max"
                :invalid="!!p.errorAlt"
                :disabled="p.estado === 'subiendo'"
                placeholder="Describe lo que se ve en la imagen"
                data-testid="alt-pendiente"
              />
              <small v-if="p.errorAlt" class="campo__error" data-testid="error-alt-pendiente">{{
                p.errorAlt
              }}</small>
            </div>
            <div class="campo">
              <label :for="`leyenda-pendiente-${p.clave}`">Leyenda (opcional)</label>
              <InputText
                :id="`leyenda-pendiente-${p.clave}`"
                v-model="p.leyenda"
                :maxlength="LIMITES_SECCION.leyenda"
                :invalid="!!p.errorLeyenda"
                :disabled="p.estado === 'subiendo'"
                data-testid="leyenda-pendiente"
              />
              <small
                v-if="p.errorLeyenda"
                class="campo__error"
                data-testid="error-leyenda-pendiente"
                >{{ p.errorLeyenda }}</small
              >
            </div>
          </template>
          <ProgressBar
            v-if="p.estado === 'subiendo'"
            mode="indeterminate"
            class="pendiente__progreso"
            aria-label="Subiendo imagen"
          />
          <small v-if="p.error" class="campo__error" role="alert" data-testid="error-pendiente">{{
            p.error
          }}</small>
        </div>
        <Button
          v-if="p.estado !== 'subiendo' && p.estado !== 'subida'"
          icon="pi pi-times"
          text
          rounded
          :aria-label="`Quitar ${p.archivo.name}`"
          :disabled="subiendo"
          @click="quitar(p)"
        />
        <i
          v-if="p.estado === 'subida'"
          class="pi pi-check-circle pendiente__ok"
          aria-hidden="true"
        />
      </li>
    </ul>

    <ProgressBar
      v-if="subiendo"
      :value="avance"
      class="imagenes-seccion__avance"
      aria-label="Progreso de la subida"
    />
    <Message v-if="resultado" :severity="resultado.severidad" data-testid="resultado-subida">{{
      resultado.texto
    }}</Message>

    <div v-if="pendientes.length > 0" class="imagenes-seccion__botones">
      <Button
        :label="porSubir.length === 1 ? 'Subir 1 imagen' : `Subir ${porSubir.length} imágenes`"
        icon="pi pi-upload"
        :disabled="porSubir.length === 0"
        :loading="subiendo"
        data-testid="subir-todas"
        @click="subirTodas"
      />
      <Button
        label="Limpiar lista"
        severity="secondary"
        text
        :disabled="subiendo"
        @click="limpiarSubidas"
      />
    </div>

    <ConfirmarAccion
      v-model:visible="confirmar"
      titulo="¿Eliminar esta imagen?"
      :mensaje="`Se quitará la imagen «${porEliminar?.altText ?? ''}» de la sección y del sitio público.`"
      accion="Eliminar imagen"
      :procesando="eliminando"
      @confirmar="eliminar"
    />
  </section>
</template>

<style scoped>
.imagenes-seccion {
  display: grid;
  gap: 0.75rem;
  max-width: 48rem;
}

.imagenes-seccion h2 {
  margin: 0;
  font-size: 1.1rem;
}

.imagenes-seccion__lista,
.pendientes {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: 0.75rem;
}

.imagen,
.pendiente {
  display: grid;
  gap: 0.5rem;
  padding: 0.75rem;
  border: 1px solid var(--p-content-border-color);
  border-radius: 0.75rem;
  background: var(--p-content-background);
}

.imagen--arrastrada {
  opacity: 0.5;
}

.imagen--destino {
  border-color: var(--primary);
  box-shadow: 0 0 0 2px var(--primary-soft);
}

.imagen__cabecera {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  flex-wrap: wrap;
}

.imagen__asa {
  cursor: grab;
  color: var(--p-text-muted-color);
}

.imagen__miniatura {
  width: 6rem;
  height: 4rem;
  object-fit: cover;
  border-radius: 0.375rem;
}

.imagen__acciones {
  display: flex;
  gap: 0.125rem;
  margin-left: auto;
}

.imagen__textos {
  display: grid;
  gap: 0.5rem;
}

.imagen__guardar {
  display: flex;
  align-items: center;
  gap: 0.75rem;
}

.campo {
  display: grid;
  gap: 0.25rem;
}

.campo__error,
.requerido {
  color: var(--p-red-600, #b3261e);
}

.subida {
  display: grid;
  gap: 0.5rem;
  justify-items: start;
  padding: 1rem;
  border: 2px dashed var(--p-content-border-color);
  border-radius: 0.75rem;
}

.subida--arrastrando {
  border-color: var(--primary);
  background: var(--primary-soft);
}

.subida__etiqueta {
  font-weight: 600;
}

.subida__input {
  position: absolute;
  width: 1px;
  height: 1px;
  opacity: 0;
}

.pendiente {
  grid-template-columns: auto 1fr auto;
  align-items: start;
}

.pendiente--error,
.pendiente--invalida {
  border-color: var(--p-red-600, #b3261e);
}

.pendiente--subida {
  border-color: var(--p-green-600, #2e7d32);
}

.pendiente__cuerpo {
  display: grid;
  gap: 0.5rem;
  min-width: 0;
}

.pendiente__nombre {
  margin: 0;
  overflow-wrap: anywhere;
}

.pendiente__ok {
  color: var(--p-green-600, #2e7d32);
  font-size: 1.25rem;
}

.pendiente__progreso,
.imagenes-seccion__avance {
  width: 100%;
  height: 0.5rem;
}

.imagenes-seccion__botones {
  display: flex;
  gap: 0.5rem;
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
