<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'

import { ApiError, api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import {
  ANCHO_MINIMO,
  leerDimensiones as leerDimensionesNavegador,
  validarImagen,
  type Dimensiones,
} from '@/components/comunes/imagenes'

/**
 * ADM-022: alta rápida de un producto (API-032) con solo el nombre y la imagen principal. Crea el
 * borrador y abre su formulario completo (ADM-023). La imagen se valida en el navegador antes de
 * subirla; el nombre repetido (409 nombre_duplicado) se muestra junto al campo.
 */
export interface ProductoCreado {
  id: string
  sku: string
  nombre: string
  slug: string
  estado: string
  imagenPrincipal: string
}

const NOMBRE_MAX = 120

const visible = defineModel<boolean>('visible', { required: true })
const props = withDefaults(
  defineProps<{ leerDimensiones?: (archivo: Blob) => Promise<Dimensiones> }>(),
  { leerDimensiones: undefined },
)
const emit = defineEmits<{ creado: [producto: ProductoCreado] }>()

const router = useRouter()
const form = useErroresFormulario()
const nombre = ref('')
const archivo = ref<File>()
const vistaPrevia = ref('')
const guardando = ref(false)
const entrada = ref<HTMLInputElement>()

const listo = computed(() => nombre.value.trim() !== '' && !!archivo.value && !guardando.value)

function soltarVistaPrevia() {
  if (vistaPrevia.value) URL.revokeObjectURL(vistaPrevia.value)
  vistaPrevia.value = ''
}
onBeforeUnmount(soltarVistaPrevia)

watch(visible, (abierto) => {
  if (!abierto) return
  nombre.value = ''
  archivo.value = undefined
  soltarVistaPrevia()
  form.limpiar()
})

async function elegir(evento: Event) {
  const elegido = (evento.target as HTMLInputElement).files?.[0]
  if (!elegido) return
  const campos = { ...form.campos.value }
  delete campos.archivo
  form.campos.value = campos
  const resultado = await validarImagen(
    elegido,
    'producto',
    props.leerDimensiones ?? leerDimensionesNavegador,
  )
  if (!resultado.ok) {
    archivo.value = undefined
    soltarVistaPrevia()
    form.fijar('archivo', resultado.error)
    return
  }
  archivo.value = elegido
  soltarVistaPrevia()
  vistaPrevia.value = URL.createObjectURL(elegido)
}

async function crear() {
  form.limpiar()
  const limpio = nombre.value.trim()
  if (!limpio) form.fijar('nombre', 'Escribe el nombre del producto.')
  else if (limpio.length > NOMBRE_MAX) form.fijar('nombre', `Hasta ${NOMBRE_MAX} caracteres.`)
  if (!archivo.value) form.fijar('archivo', 'Elige la imagen principal.')
  if (form.hayErrores.value) return

  const datos = new FormData()
  datos.append('nombre', limpio)
  datos.append('archivo', archivo.value!)
  guardando.value = true
  try {
    const producto = await api<ProductoCreado>('/products', { method: 'POST', body: datos })
    visible.value = false
    emit('creado', producto)
    await router.push({ name: 'producto', params: { id: producto.id } })
  } catch (e) {
    if (e instanceof ApiError && e.code === 'nombre_duplicado') form.fijar('nombre', e.message)
    else if (e instanceof ApiError && e.tipo !== 'validacion' && e.status === 400)
      form.fijar('archivo', e.message)
    else form.capturar(e)
  } finally {
    guardando.value = false
  }
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    modal
    header="Nuevo producto"
    class="alta-rapida"
    :pt="{ root: { 'data-testid': 'alta-rapida' } }"
  >
    <p class="texto-secundario">
      Empieza con el nombre y la foto principal. Se guarda como borrador y después completas precio,
      categoría y datos fiscales.
    </p>
    <ResumenErrores
      :errores="form.resumen.value"
      :general="form.general.value"
      :reintentar="form.reintentar.value"
      :etiquetas="{ nombre: 'Nombre', archivo: 'Imagen principal' }"
    />
    <form class="alta-rapida__form" @submit.prevent="crear">
      <label for="alta-nombre">Nombre *</label>
      <InputText
        id="alta-nombre"
        v-model="nombre"
        :maxlength="NOMBRE_MAX"
        :invalid="!!form.de('nombre')"
        autofocus
        data-testid="alta-nombre"
      />
      <small v-if="form.de('nombre')" class="campo__error" data-testid="error-nombre">{{
        form.de('nombre')
      }}</small>

      <label for="alta-archivo">Imagen principal *</label>
      <input
        id="alta-archivo"
        ref="entrada"
        type="file"
        accept="image/jpeg,image/png,image/webp"
        data-testid="alta-archivo"
        @change="elegir"
      />
      <small class="texto-secundario"
        >JPG, PNG o WebP de al menos {{ ANCHO_MINIMO.producto }} px de ancho y hasta 5 MB.</small
      >
      <small v-if="form.de('archivo')" class="campo__error" data-testid="error-archivo">{{
        form.de('archivo')
      }}</small>
      <img
        v-if="vistaPrevia"
        :src="vistaPrevia"
        alt="Vista previa de la imagen principal"
        class="alta-rapida__vista"
      />

      <div class="alta-rapida__botones">
        <Button type="button" label="Cancelar" severity="secondary" text @click="visible = false" />
        <Button
          type="submit"
          label="Crear borrador"
          :loading="guardando"
          :disabled="!listo"
          data-testid="alta-crear"
        />
      </div>
    </form>
  </Dialog>
</template>

<style scoped>
.alta-rapida__form {
  display: grid;
  gap: 0.5rem;
  min-width: min(28rem, 85vw);
}

.alta-rapida__vista {
  max-width: 12rem;
  border-radius: 0.5rem;
}

.alta-rapida__botones {
  display: flex;
  justify-content: flex-end;
  gap: 0.5rem;
  margin-top: 0.5rem;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}
</style>
