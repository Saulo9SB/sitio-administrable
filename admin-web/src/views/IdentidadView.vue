<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { onBeforeRouteLeave, useRouter, type RouteLocationNormalized } from 'vue-router'
import Button from 'primevue/button'
import ColorPicker from 'primevue/colorpicker'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import RadioButton from 'primevue/radiobutton'
import { esHexValido, generarTema, normalizarHex, type Tema } from '@sitio/tema'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ConfirmarAccion from '@/components/comunes/ConfirmarAccion.vue'
import ModificadoPor from '@/components/comunes/ModificadoPor.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import SubirImagen from '@/components/comunes/SubirImagen.vue'
import { urlArchivo } from '@/components/comunes/imagenes'
import VistaPreviaTema from '@/components/tema/VistaPreviaTema.vue'
import { useIdentidadStore } from '@/stores/identidad'
import { aplicarTema, type PaletaApi, type TemaApi } from '@/tema/temaAdmin'

/**
 * ADM-039: identidad visual. El negocio elige una paleta predefinida o captura dos colores;
 * la vista previa usa el mismo generador que el sitio público (@sitio/tema), así que lo que
 * se ve aquí es lo que verá el cliente. Guardar aplica el tema al admin al momento (ADM-040).
 * ADM-041: logo del negocio (PUT /tema/logo: PNG, WebP o SVG, ≤ 1 MB, alt de 3 a 150). Se sube
 * aparte de los colores: subirlo (o que la API lo rechace) no toca los colores sin guardar.
 */
const PERSONALIZADA = 'personalizada'
const ALT_LOGO_MIN = 3
const ALT_LOGO_MAX = 150

/** Respuesta de `PUT /tema/logo` (API-069). */
interface LogoApi {
  clave: string
  alt: string
  formato: 'webp' | 'svg'
}

const identidad = useIdentidadStore()
const errores = useErroresFormulario()
const erroresLogo = useErroresFormulario()
const paletas = ref<PaletaApi[]>([])
const guardado = ref<TemaApi>()
const eleccion = ref<string>('')
const marca = ref('')
const acento = ref('')
const altLogo = ref('')
const cargando = ref(true)
const guardando = ref(false)
const exito = ref('')
const exitoLogo = ref('')

const logoPrevia = computed(() =>
  guardado.value?.logoClave
    ? { url: urlArchivo(guardado.value.logoClave), alt: guardado.value.logoAlt ?? '' }
    : null,
)

const paletaElegida = computed(() => paletas.value.find((p) => p.id === eleccion.value))

/** Colores que se están probando: los de la paleta elegida o los capturados. */
const colores = computed(() =>
  eleccion.value === PERSONALIZADA
    ? { marca: marca.value, acento: acento.value }
    : {
        marca: paletaElegida.value?.colorMarca ?? '',
        acento: paletaElegida.value?.colorAcento ?? '',
      },
)

const coloresValidos = computed(
  () => esHexValido(colores.value.marca) && esHexValido(colores.value.acento),
)

const tema = computed<Tema | undefined>(() =>
  coloresValidos.value
    ? generarTema({
        marca: normalizarHex(colores.value.marca),
        acento: normalizarHex(colores.value.acento),
      })
    : undefined,
)

const sucio = computed(() => {
  const g = guardado.value
  if (!g) return false
  if (eleccion.value === PERSONALIZADA) {
    return (
      !g.personalizado ||
      normalizar(marca.value) !== g.colorMarca ||
      normalizar(acento.value) !== g.colorAcento
    )
  }
  return g.personalizado || eleccion.value !== g.paleta.id
})

function normalizar(hex: string) {
  return esHexValido(hex) ? normalizarHex(hex) : hex
}

function restablecer(t: TemaApi) {
  guardado.value = t
  eleccion.value = t.personalizado ? PERSONALIZADA : t.paleta.id
  marca.value = t.colorMarca
  acento.value = t.colorAcento
  errores.limpiar()
}

onMounted(async () => {
  try {
    const [lista, actual] = await Promise.all([
      api<PaletaApi[]>('/tema/paletas'),
      api<TemaApi>('/tema'),
    ])
    paletas.value = lista
    restablecer(actual)
    altLogo.value = actual.logoAlt ?? ''
    identidad.desdeTema(actual)
  } catch (e) {
    errores.capturar(e)
  } finally {
    cargando.value = false
  }
})

function validarLocal(): boolean {
  errores.limpiar()
  if (eleccion.value !== PERSONALIZADA) return true
  if (!esHexValido(marca.value))
    errores.fijar('personalizada.colorMarca', 'Debe ser un color #rrggbb (ej. #1d4f80).')
  if (!esHexValido(acento.value))
    errores.fijar('personalizada.colorAcento', 'Debe ser un color #rrggbb (ej. #dd620b).')
  return !errores.hayErrores.value
}

async function guardar() {
  if (!validarLocal()) return
  guardando.value = true
  exito.value = ''
  try {
    const cuerpo =
      eleccion.value === PERSONALIZADA
        ? {
            personalizada: {
              colorMarca: normalizarHex(marca.value),
              colorAcento: normalizarHex(acento.value),
            },
          }
        : { paletaId: eleccion.value }
    const nuevo = await api<TemaApi>('/tema', { method: 'PUT', body: cuerpo })
    restablecer(nuevo)
    aplicarTema({ marca: nuevo.colorMarca, acento: nuevo.colorAcento })
    exito.value = 'Guardamos la identidad. El sitio público la mostrará en unos minutos.'
  } catch (e) {
    errores.capturar(e)
  } finally {
    guardando.value = false
  }
}

function descartar() {
  if (guardado.value) restablecer(guardado.value)
}

/** Antes de subir el logo: el alt es obligatorio (3 a 150 caracteres, como la API). */
function validarAltLogo(): boolean {
  erroresLogo.limpiar()
  exitoLogo.value = ''
  const alt = altLogo.value.trim()
  if (!alt) erroresLogo.fijar('alt', 'El texto alternativo es obligatorio.')
  else if (alt.length < ALT_LOGO_MIN || alt.length > ALT_LOGO_MAX)
    erroresLogo.fijar(
      'alt',
      `El texto alternativo debe tener de ${ALT_LOGO_MIN} a ${ALT_LOGO_MAX} caracteres.`,
    )
  return !erroresLogo.hayErrores.value
}

function logoSubido(respuesta: unknown) {
  const logo = respuesta as LogoApi
  // Solo se actualiza el logo guardado: los colores que el usuario aún no guarda se quedan igual.
  if (guardado.value)
    guardado.value = { ...guardado.value, logoClave: logo.clave, logoAlt: logo.alt }
  altLogo.value = logo.alt
  identidad.fijarLogo({ clave: logo.clave, alt: logo.alt })
  exitoLogo.value = 'Guardamos el logo.'
}

function logoRechazado(_mensaje: string, campos?: Record<string, string[]>) {
  exitoLogo.value = ''
  // El error del archivo lo muestra SubirImagen junto a su campo; el del alt va junto al alt.
  const alt = campos?.alt?.[0]
  if (alt) erroresLogo.fijar('alt', alt)
}

// El ColorPicker de PrimeVue trabaja sin "#".
const conGato = (valor: string) => `#${valor.replace('#', '')}`
function marcaDesdePicker(valor: string | undefined) {
  if (valor) marca.value = conGato(valor)
}
function acentoDesdePicker(valor: string | undefined) {
  if (valor) acento.value = conGato(valor)
}

// Salir con cambios sin guardar pide confirmación.
const router = useRouter()
const confirmarSalida = ref(false)
let destino: RouteLocationNormalized | undefined
let salirSinPreguntar = false
onBeforeRouteLeave((to) => {
  if (!sucio.value || salirSinPreguntar) return true
  destino = to
  confirmarSalida.value = true
  return false
})
function salir() {
  salirSinPreguntar = true
  confirmarSalida.value = false
  if (destino) void router.push(destino.fullPath)
}

const etiquetas = {
  'personalizada.colorMarca': 'Color de marca',
  'personalizada.colorAcento': 'Color de acento',
}
</script>

<template>
  <section class="vista identidad">
    <h1>Identidad</h1>
    <p class="texto-secundario">Colores de tu negocio en la tienda y en este panel.</p>
    <ModificadoPor :modificado="guardado?.modificado" />

    <ResumenErrores
      :errores="errores.resumen.value"
      :general="errores.general.value"
      :reintentar="errores.reintentar.value"
      :etiquetas="etiquetas"
    />
    <Message v-if="exito" severity="success" data-testid="exito">{{ exito }}</Message>

    <p v-if="cargando">Cargando…</p>

    <section v-else class="identidad__logo" aria-labelledby="titulo-logo">
      <h2 id="titulo-logo">Logo</h2>
      <p class="texto-secundario">
        Se muestra en el encabezado de la tienda y de este panel. Sin logo, se muestra el nombre
        comercial.
      </p>
      <div class="campo">
        <label for="campo-logo.alt">Texto alternativo del logo</label>
        <InputText
          id="campo-logo.alt"
          v-model="altLogo"
          :invalid="!!erroresLogo.de('alt')"
          :maxlength="ALT_LOGO_MAX"
          aria-describedby="contador-logo-alt"
          data-testid="alt-logo"
        />
        <small id="contador-logo-alt" class="texto-secundario" data-testid="contador-alt-logo"
          >{{ altLogo.length }}/{{ ALT_LOGO_MAX }}</small
        >
        <small v-if="erroresLogo.de('alt')" class="campo__error" data-testid="error-alt-logo">{{
          erroresLogo.de('alt')
        }}</small>
      </div>
      <SubirImagen
        uso="logo"
        ruta="/tema/logo"
        metodo="PUT"
        etiqueta="Archivo del logo"
        :campos="{ alt: altLogo.trim() }"
        :antes-de-subir="validarAltLogo"
        @subida="logoSubido"
        @error="logoRechazado"
      />
      <Message v-if="exitoLogo" severity="success" data-testid="exito-logo">{{
        exitoLogo
      }}</Message>
    </section>

    <form v-if="!cargando" class="identidad__cuerpo" @submit.prevent="guardar">
      <fieldset class="identidad__paletas">
        <legend>Paleta</legend>
        <label v-for="p in paletas" :key="p.id" class="paleta" :data-testid="`paleta-${p.clave}`">
          <RadioButton v-model="eleccion" :value="p.id" name="paleta" />
          <span class="paleta__muestras" aria-hidden="true">
            <span :style="{ background: p.colorMarca }" />
            <span :style="{ background: p.colorAcento }" />
          </span>
          {{ p.nombre }}
        </label>
        <label class="paleta" data-testid="paleta-personalizada">
          <RadioButton v-model="eleccion" :value="PERSONALIZADA" name="paleta" />
          <i class="pi pi-palette" aria-hidden="true" /> Personalizada
        </label>
      </fieldset>

      <div v-if="eleccion === PERSONALIZADA" class="identidad__colores">
        <div class="campo">
          <label for="campo-personalizada.colorMarca">Color de marca</label>
          <div class="campo__fila">
            <ColorPicker
              :model-value="marca.replace('#', '')"
              aria-label="Elegir color de marca"
              @update:model-value="marcaDesdePicker"
            />
            <InputText
              id="campo-personalizada.colorMarca"
              v-model="marca"
              :invalid="!!errores.de('personalizada.colorMarca')"
              maxlength="7"
              data-testid="hex-marca"
            />
          </div>
          <small v-if="errores.de('personalizada.colorMarca')" class="campo__error">{{
            errores.de('personalizada.colorMarca')
          }}</small>
        </div>
        <div class="campo">
          <label for="campo-personalizada.colorAcento">Color de acento</label>
          <div class="campo__fila">
            <ColorPicker
              :model-value="acento.replace('#', '')"
              aria-label="Elegir color de acento"
              @update:model-value="acentoDesdePicker"
            />
            <InputText
              id="campo-personalizada.colorAcento"
              v-model="acento"
              :invalid="!!errores.de('personalizada.colorAcento')"
              maxlength="7"
              data-testid="hex-acento"
            />
          </div>
          <small v-if="errores.de('personalizada.colorAcento')" class="campo__error">{{
            errores.de('personalizada.colorAcento')
          }}</small>
        </div>
      </div>

      <Message v-if="tema?.ajustado" severity="info" data-testid="aviso-ajuste">
        Ajustamos tu color para que el texto se lea.
      </Message>

      <div v-if="tema" class="identidad__previas">
        <VistaPreviaTema
          :tokens="tema.claro"
          modo="claro"
          :logo="logoPrevia"
          :nombre="identidad.nombre"
        />
        <VistaPreviaTema
          :tokens="tema.oscuro"
          modo="oscuro"
          :logo="logoPrevia"
          :nombre="identidad.nombre"
        />
      </div>

      <div class="identidad__botones">
        <Button
          type="submit"
          label="Guardar"
          icon="pi pi-check"
          :loading="guardando"
          :disabled="!sucio"
          data-testid="guardar"
        />
        <Button
          type="button"
          label="Descartar"
          severity="secondary"
          text
          :disabled="!sucio"
          @click="descartar"
        />
      </div>
    </form>

    <ConfirmarAccion
      v-model:visible="confirmarSalida"
      titulo="¿Salir sin guardar?"
      mensaje="Tienes cambios de identidad sin guardar. Si sales, se perderán."
      accion="Salir sin guardar"
      @confirmar="salir"
    />
  </section>
</template>

<style scoped>
.identidad__cuerpo {
  display: grid;
  gap: 1.25rem;
  max-width: 60rem;
}

.identidad__logo {
  display: grid;
  gap: 0.75rem;
  max-width: 60rem;
  margin-bottom: 1.5rem;
}

.identidad__logo h2 {
  margin: 0;
  font-size: 1.1rem;
}

.identidad__paletas {
  border: 0;
  padding: 0;
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
}

.identidad__paletas legend {
  font-weight: 600;
  margin-bottom: 0.5rem;
}

.paleta {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.5rem 0.75rem;
  border: 1px solid var(--p-content-border-color);
  border-radius: 0.5rem;
  cursor: pointer;
}

.paleta__muestras {
  display: inline-flex;
}

.paleta__muestras span {
  width: 1rem;
  height: 1rem;
  border-radius: 999px;
  border: 1px solid var(--p-content-border-color);
}

.identidad__colores {
  display: flex;
  flex-wrap: wrap;
  gap: 1.5rem;
}

.campo {
  display: grid;
  gap: 0.25rem;
}

.campo__fila {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}

.identidad__previas {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr));
  gap: 1rem;
}

.identidad__botones {
  display: flex;
  gap: 0.5rem;
}
</style>
