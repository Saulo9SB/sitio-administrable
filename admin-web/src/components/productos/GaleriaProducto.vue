<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'

import { api, ApiError } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ConfirmarAccion from '@/components/comunes/ConfirmarAccion.vue'
import SubirImagen from '@/components/comunes/SubirImagen.vue'
import { urlVariante, type Dimensiones } from '@/components/comunes/imagenes'
import { useOrdenable } from '@/components/secciones/orden'
import { errorAltProducto, LIMITES_PRODUCTO, type ImagenProducto } from './tipos'

/**
 * ADM-024: galería del producto (API-036), hasta 5 imágenes con una principal.
 * - Agregar: texto alternativo obligatorio (5–150) antes de subir; SubirImagen valida el archivo
 *   (uso `producto`) y lo envía multipart (`archivo` + `alt`). Con 5 imágenes "Agregar" se
 *   deshabilita y se explica por qué.
 * - Marcar principal y editar el alt (PUT …/images/{id}); reemplazar el archivo
 *   (PUT …/images/{id}/archivo, conserva alt, orden y principal).
 * - Ordenar arrastrando o con subir/bajar (PUT …/images/orden con todos los ids).
 * - Eliminar con confirmación. La principal no se elimina (409 principal_requerida): se explica que
 *   primero hay que elegir otra.
 */
const props = defineProps<{
  productoId: string
  imagenes: ImagenProducto[]
  /** Lector de dimensiones de la imagen (para pruebas). */
  leerDimensiones?: (archivo: Blob) => Promise<Dimensiones>
}>()

const emit = defineEmits<{ imagenes: [imagenes: ImagenProducto[]] }>()

const base = computed(() => `/products/${props.productoId}/images`)
const errores = useErroresFormulario()
const aviso = ref('')
const exito = ref('')

const lista = ref<ImagenProducto[]>([...props.imagenes])
const alts = ref<Record<string, string>>({})
const erroresAlt = ref<Record<string, string | undefined>>({})

watch(
  () => props.imagenes,
  (imagenes) => {
    lista.value = [...imagenes]
    // Lo que el usuario está escribiendo se conserva; las imágenes nuevas toman su alt.
    const nuevos: Record<string, string> = {}
    for (const i of imagenes) nuevos[i.id] = alts.value[i.id] ?? i.textoAlternativo
    alts.value = nuevos
  },
  { immediate: true },
)

const lleno = computed(() => lista.value.length >= LIMITES_PRODUCTO.imagenes)

function avisar() {
  errores.limpiar()
  aviso.value = ''
  exito.value = ''
}

function publicar(nuevas: ImagenProducto[]) {
  lista.value = nuevas
  emit('imagenes', nuevas)
}

// ---- Orden
const contenedor = ref<HTMLElement>()
const orden = useOrdenable({
  lista,
  id: (i) => i.id,
  nombre: (i) => `La imagen "${i.textoAlternativo}"`,
  contenedor,
  guardar: async (nuevas) => {
    avisar()
    publicar(
      await api<ImagenProducto[]>(`${base.value}/orden`, {
        method: 'PUT',
        body: { ids: nuevas.map((i) => i.id) },
      }),
    )
  },
  alFallar: (e) => errores.capturar(e),
})

// ---- Principal y texto alternativo
const ocupada = ref<string>()

async function marcarPrincipal(imagen: ImagenProducto) {
  avisar()
  ocupada.value = imagen.id
  try {
    // Sin alt: la API solo cambia la principal.
    const r = await api<ImagenProducto>(`${base.value}/${imagen.id}`, {
      method: 'PUT',
      body: { alt: null, esPrincipal: true },
    })
    publicar(lista.value.map((i) => ({ ...i, esPrincipal: i.id === r.id })))
    exito.value = 'Cambiamos la imagen principal.'
  } catch (e) {
    errores.capturar(e)
  } finally {
    ocupada.value = undefined
  }
}

async function guardarAlt(imagen: ImagenProducto) {
  avisar()
  const alt = alts.value[imagen.id] ?? ''
  const local = errorAltProducto(alt)
  erroresAlt.value = { ...erroresAlt.value, [imagen.id]: local }
  if (local) return
  ocupada.value = imagen.id
  try {
    const r = await api<ImagenProducto>(`${base.value}/${imagen.id}`, {
      method: 'PUT',
      body: { alt: alt.trim(), esPrincipal: imagen.esPrincipal },
    })
    alts.value = { ...alts.value, [r.id]: r.textoAlternativo }
    publicar(lista.value.map((i) => (i.id === r.id ? { ...i, ...r } : i)))
    exito.value = 'Guardamos el texto alternativo.'
  } catch (e) {
    if (e instanceof ApiError && e.campos.alt?.[0])
      erroresAlt.value = { ...erroresAlt.value, [imagen.id]: e.campos.alt[0] }
    else errores.capturar(e)
  } finally {
    ocupada.value = undefined
  }
}

// ---- Agregar
const agregando = ref(false)
const altNuevo = ref('')
const errorAltNuevo = ref<string>()

function abrirAgregar() {
  avisar()
  agregando.value = !agregando.value
  altNuevo.value = ''
  errorAltNuevo.value = undefined
}

function validarAltNuevo(): boolean {
  avisar()
  errorAltNuevo.value = errorAltProducto(altNuevo.value)
  if (errorAltNuevo.value) document.getElementById('alt-nueva-imagen')?.focus()
  return !errorAltNuevo.value
}

function alAgregar(respuesta: unknown) {
  const r = respuesta as ImagenProducto
  publicar([...lista.value, r])
  agregando.value = false
  altNuevo.value = ''
  exito.value = 'Agregamos la imagen.'
}

function alFallarAgregar(_mensaje: string, campos?: Record<string, string[]>) {
  // El error del archivo lo muestra SubirImagen; el del alt va junto al alt.
  const alt = campos?.alt?.[0]
  if (alt) errorAltNuevo.value = alt
}

// ---- Reemplazar archivo
const reemplazando = ref<string>()

function alternarReemplazo(id: string) {
  avisar()
  reemplazando.value = reemplazando.value === id ? undefined : id
}

function alReemplazar(respuesta: unknown) {
  const r = respuesta as ImagenProducto
  publicar(
    lista.value.map((i) =>
      i.id === r.id ? { ...i, imagenClave: r.imagenClave, ancho: r.ancho, alto: r.alto } : i,
    ),
  )
  reemplazando.value = undefined
  exito.value = 'Reemplazamos el archivo; el texto alternativo y el orden no cambiaron.'
}

// ---- Eliminar
const MENSAJE_PRINCIPAL =
  'Es la imagen principal: primero marca otra como principal y después podrás eliminar esta.'
const MENSAJE_UNICA =
  'Es la única imagen y la principal del producto: agrega otra, márcala como principal y después elimina esta.'

const confirmar = ref(false)
const porEliminar = ref<ImagenProducto>()
const eliminando = ref(false)

function pedirEliminar(imagen: ImagenProducto) {
  avisar()
  if (imagen.esPrincipal) {
    aviso.value = lista.value.length === 1 ? MENSAJE_UNICA : MENSAJE_PRINCIPAL
    return
  }
  porEliminar.value = imagen
  confirmar.value = true
}

async function eliminar() {
  const imagen = porEliminar.value
  if (!imagen) return
  eliminando.value = true
  try {
    await api(`${base.value}/${imagen.id}`, { method: 'DELETE' })
    // La API renumera el orden de las que siguen; aquí se hace igual.
    publicar(lista.value.filter((i) => i.id !== imagen.id).map((i, n) => ({ ...i, orden: n + 1 })))
    exito.value = 'Eliminamos la imagen.'
  } catch (e) {
    if (e instanceof ApiError && e.code === 'principal_requerida')
      aviso.value = `${e.message} ${MENSAJE_PRINCIPAL}`
    else errores.capturar(e)
  } finally {
    confirmar.value = false
    eliminando.value = false
  }
}
</script>

<template>
  <section
    id="campo-imagenes"
    class="galeria"
    tabindex="-1"
    aria-labelledby="titulo-galeria"
    data-testid="galeria-producto"
  >
    <h2 id="titulo-galeria">Imágenes</h2>
    <p class="texto-secundario" data-testid="conteo-imagenes">
      {{ lista.length }} de {{ LIMITES_PRODUCTO.imagenes }} imágenes. La principal se muestra en la
      lista y en la tarjeta de la tienda; las demás, en este orden en el detalle.
    </p>

    <Message v-if="aviso" severity="warn" role="alert" data-testid="aviso-galeria">{{
      aviso
    }}</Message>
    <Message v-if="errores.general.value" severity="error" role="alert" data-testid="error-galeria">
      {{ errores.general.value }}
    </Message>
    <Message
      v-for="(e, i) in errores.resumen.value"
      :key="i"
      severity="error"
      role="alert"
      data-testid="error-galeria"
      >{{ e.mensaje }}</Message
    >
    <Message v-if="exito" severity="success" data-testid="exito-galeria">{{ exito }}</Message>
    <p class="solo-lectores" aria-live="polite">{{ orden.anuncio.value }}</p>

    <ol ref="contenedor" class="galeria__lista" data-testid="lista-imagenes">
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
          <img
            :src="urlVariante(img.imagenClave, 400)"
            :alt="img.textoAlternativo"
            class="imagen__miniatura"
          />
          <span v-if="img.esPrincipal" class="imagen__principal" data-testid="principal">
            <i class="pi pi-star-fill" aria-hidden="true" /> Principal
          </span>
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
              v-if="!img.esPrincipal"
              label="Marcar como principal"
              icon="pi pi-star"
              text
              size="small"
              :loading="ocupada === img.id"
              data-testid="marcar-principal"
              @click="marcarPrincipal(img)"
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

        <form class="imagen__alt" novalidate @submit.prevent="guardarAlt(img)">
          <label :for="`alt-${img.id}`">Texto alternativo</label>
          <div class="imagen__fila">
            <InputText
              :id="`alt-${img.id}`"
              v-model="alts[img.id]"
              :maxlength="LIMITES_PRODUCTO.alt.max"
              :invalid="!!erroresAlt[img.id]"
              data-testid="alt"
            />
            <Button
              type="submit"
              label="Guardar texto"
              size="small"
              severity="secondary"
              :loading="ocupada === img.id"
              data-testid="guardar-alt"
            />
          </div>
          <small v-if="erroresAlt[img.id]" class="campo__error" data-testid="error-alt">{{
            erroresAlt[img.id]
          }}</small>
        </form>

        <SubirImagen
          v-if="reemplazando === img.id"
          uso="producto"
          :ruta="`${base}/${img.id}/archivo`"
          metodo="PUT"
          etiqueta="Nuevo archivo (conserva el texto alternativo y el orden)"
          :leer-dimensiones="props.leerDimensiones"
          @subida="alReemplazar"
        />
      </li>
    </ol>

    <div class="galeria__agregar">
      <Button
        label="Agregar imagen"
        icon="pi pi-plus"
        severity="secondary"
        :disabled="lleno"
        :aria-expanded="agregando"
        :aria-describedby="lleno ? 'galeria-limite' : undefined"
        data-testid="agregar-imagen"
        @click="abrirAgregar"
      />
      <small v-if="lleno" id="galeria-limite" class="texto-secundario" data-testid="aviso-limite"
        >Ya tiene {{ LIMITES_PRODUCTO.imagenes }} imágenes, el máximo. Elimina una para agregar
        otra.</small
      >
    </div>

    <div v-if="agregando && !lleno" class="galeria__nueva" data-testid="nueva-imagen">
      <div class="campo">
        <label for="alt-nueva-imagen">Texto alternativo <span class="requerido">*</span></label>
        <InputText
          id="alt-nueva-imagen"
          v-model="altNuevo"
          :maxlength="LIMITES_PRODUCTO.alt.max"
          :invalid="!!errorAltNuevo"
          placeholder="Describe lo que se ve en la imagen"
          aria-describedby="contador-alt-nueva"
          data-testid="alt-nueva"
        />
        <small id="contador-alt-nueva" class="texto-secundario" data-testid="contador-alt-nueva"
          >{{ altNuevo.length }}/{{ LIMITES_PRODUCTO.alt.max }}</small
        >
        <small v-if="errorAltNuevo" class="campo__error" data-testid="error-alt-nueva">{{
          errorAltNuevo
        }}</small>
      </div>
      <SubirImagen
        uso="producto"
        :ruta="base"
        etiqueta="Archivo de la imagen"
        :campos="{ alt: altNuevo.trim() }"
        :antes-de-subir="validarAltNuevo"
        :leer-dimensiones="props.leerDimensiones"
        @subida="alAgregar"
        @error="alFallarAgregar"
      />
    </div>

    <ConfirmarAccion
      v-model:visible="confirmar"
      titulo="¿Eliminar esta imagen?"
      :mensaje="`Se quitará la imagen «${porEliminar?.textoAlternativo ?? ''}» del producto y de la tienda.`"
      accion="Eliminar imagen"
      :procesando="eliminando"
      @confirmar="eliminar"
    />
  </section>
</template>

<style scoped>
.galeria {
  display: grid;
  gap: 0.75rem;
}

.galeria h2 {
  margin: 0;
  font-size: 1.1rem;
}

.galeria__lista {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: 0.75rem;
}

.imagen {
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
  width: 5rem;
  height: 5rem;
  object-fit: cover;
  border-radius: 0.375rem;
}

.imagen__principal {
  display: inline-flex;
  align-items: center;
  gap: 0.25rem;
  font-weight: 600;
  color: var(--primary);
}

.imagen__acciones {
  display: flex;
  align-items: center;
  gap: 0.125rem;
  margin-left: auto;
  flex-wrap: wrap;
}

.imagen__alt,
.campo,
.galeria__nueva {
  display: grid;
  gap: 0.25rem;
}

.imagen__fila,
.galeria__agregar {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  flex-wrap: wrap;
}

.imagen__fila :deep(input) {
  flex: 1;
}

.campo__error,
.requerido {
  color: var(--p-red-600, #b3261e);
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
