<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Textarea from 'primevue/textarea'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ModificadoPor from '@/components/comunes/ModificadoPor.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import SubirImagen from '@/components/comunes/SubirImagen.vue'
import { urlVariante, type Dimensiones } from '@/components/comunes/imagenes'

/**
 * ADM-014: editor del Home con vista previa. Título y objetivo se guardan con PUT /home (API-019);
 * la imagen principal se sube aparte con PUT /home/hero (API-020, multipart `archivo` + `alt`, al
 * menos 1600 px de ancho). La vista previa imita el hero del sitio público (PUB-004): imagen de
 * fondo con el título y el objetivo encima; sin imagen, fondo del color de marca. Cada texto lleva
 * contador con el máximo que acepta la API y los errores van junto a su campo.
 */
const props = defineProps<{
  /** Lector de dimensiones de la imagen (para pruebas). */
  leerDimensiones?: (archivo: Blob) => Promise<Dimensiones>
}>()

/** Respuesta de `GET/PUT /home` y `PUT /home/hero`. */
interface HomeApi {
  title: string
  objective: string
  heroImageKey: string | null
  heroImageAlt: string | null
  modificado: { updatedAt: string; updatedBy: string }
}

/** Límites de la API (SiteSettings e ImageLimits). */
const LIMITES = {
  title: { min: 3, max: 120 },
  objective: { min: 10, max: 1000 },
  alt: { min: 5, max: 150 },
} as const

const form = useErroresFormulario()
const erroresHero = useErroresFormulario()
const home = ref<HomeApi>()
const datos = ref({ title: '', objective: '' })
const altHero = ref('')
const cargando = ref(true)
const guardando = ref(false)
const exito = ref('')
const exitoHero = ref('')

const sucio = computed(
  () =>
    !!home.value &&
    (datos.value.title !== home.value.title || datos.value.objective !== home.value.objective),
)

const fondoPrevia = computed(() =>
  home.value?.heroImageKey ? urlVariante(home.value.heroImageKey, 1600) : undefined,
)

onMounted(async () => {
  try {
    restablecer(await api<HomeApi>('/home'))
  } catch (e) {
    form.capturar(e)
  } finally {
    cargando.value = false
  }
})

function restablecer(h: HomeApi) {
  home.value = h
  datos.value = { title: h.title, objective: h.objective }
  altHero.value = h.heroImageAlt ?? ''
}

/** Mismo mensaje que la API (`TextoObligatorio`) para que el usuario vea uno solo. */
function errorTexto(valor: string, min: number, max: number): string | undefined {
  const limpio = valor.trim()
  if (!limpio) return 'Es obligatorio.'
  if (limpio.length < min || limpio.length > max)
    return `Debe tener entre ${min} y ${max} caracteres.`
  return undefined
}

function validarLocal(): boolean {
  form.limpiar()
  for (const campo of ['title', 'objective'] as const) {
    const error = errorTexto(datos.value[campo], LIMITES[campo].min, LIMITES[campo].max)
    if (error) form.fijar(campo, error)
  }
  return !form.hayErrores.value
}

async function guardar() {
  exito.value = ''
  if (!validarLocal()) return
  guardando.value = true
  try {
    const nuevo = await api<HomeApi>('/home', {
      method: 'PUT',
      body: { title: datos.value.title.trim(), objective: datos.value.objective.trim() },
    })
    home.value = nuevo
    datos.value = { title: nuevo.title, objective: nuevo.objective }
    exito.value = 'Guardamos la página de inicio. El sitio público la mostrará en unos minutos.'
  } catch (e) {
    form.capturar(e)
  } finally {
    guardando.value = false
  }
}

function descartar() {
  if (!home.value) return
  datos.value = { title: home.value.title, objective: home.value.objective }
  form.limpiar()
}

/** Antes de subir el hero: el alt es obligatorio (5 a 150 caracteres, como la API). */
function validarAltHero(): boolean {
  erroresHero.limpiar()
  exitoHero.value = ''
  const error = errorTexto(altHero.value, LIMITES.alt.min, LIMITES.alt.max)
  if (error) erroresHero.fijar('alt', error)
  return !error
}

function heroSubido(respuesta: unknown) {
  const nuevo = respuesta as HomeApi
  // Solo se toma la imagen: el título y el objetivo que el usuario está editando se conservan.
  if (home.value)
    home.value = {
      ...home.value,
      heroImageKey: nuevo.heroImageKey,
      heroImageAlt: nuevo.heroImageAlt,
      modificado: nuevo.modificado,
    }
  altHero.value = nuevo.heroImageAlt ?? altHero.value
  exitoHero.value = 'Guardamos la imagen principal.'
}

function heroRechazado(_mensaje: string, campos?: Record<string, string[]>) {
  exitoHero.value = ''
  const alt = campos?.alt?.[0]
  if (alt) erroresHero.fijar('alt', alt)
}

const etiquetas = { title: 'Título', objective: 'Objetivo' }
</script>

<template>
  <section class="vista home-contenido">
    <h1>Página de inicio</h1>
    <p class="texto-secundario">
      Lo primero que ven tus clientes: la imagen principal, el título y el objetivo del negocio.
    </p>
    <ModificadoPor :modificado="home?.modificado" />

    <ResumenErrores
      :errores="form.resumen.value"
      :general="form.general.value"
      :reintentar="form.reintentar.value"
      :etiquetas="etiquetas"
    />
    <Message v-if="exito" severity="success" data-testid="exito">{{ exito }}</Message>

    <p v-if="cargando">Cargando…</p>

    <div v-else-if="home" class="home-contenido__cuerpo">
      <div class="home-contenido__editor">
        <form class="home-contenido__form" novalidate @submit.prevent="guardar">
          <div class="campo">
            <label for="campo-title">Título</label>
            <InputText
              id="campo-title"
              v-model="datos.title"
              :invalid="!!form.de('title')"
              :maxlength="LIMITES.title.max"
              aria-describedby="contador-title"
              data-testid="titulo"
            />
            <small id="contador-title" class="texto-secundario" data-testid="contador-titulo"
              >{{ datos.title.length }}/{{ LIMITES.title.max }}</small
            >
            <small v-if="form.de('title')" class="campo__error" data-testid="error-titulo">{{
              form.de('title')
            }}</small>
          </div>

          <div class="campo">
            <label for="campo-objective">Objetivo</label>
            <Textarea
              id="campo-objective"
              v-model="datos.objective"
              :invalid="!!form.de('objective')"
              :maxlength="LIMITES.objective.max"
              rows="4"
              auto-resize
              aria-describedby="contador-objective"
              data-testid="objetivo"
            />
            <small id="contador-objective" class="texto-secundario" data-testid="contador-objetivo"
              >{{ datos.objective.length }}/{{ LIMITES.objective.max }}</small
            >
            <small v-if="form.de('objective')" class="campo__error" data-testid="error-objetivo">{{
              form.de('objective')
            }}</small>
          </div>

          <div class="home-contenido__botones">
            <Button
              type="submit"
              label="Guardar textos"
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

        <section class="home-contenido__hero" aria-labelledby="titulo-hero">
          <h2 id="titulo-hero">Imagen principal</h2>
          <div class="campo">
            <label for="campo-hero.alt">Texto alternativo de la imagen</label>
            <InputText
              id="campo-hero.alt"
              v-model="altHero"
              :invalid="!!erroresHero.de('alt')"
              :maxlength="LIMITES.alt.max"
              aria-describedby="contador-hero-alt"
              data-testid="alt-hero"
            />
            <small id="contador-hero-alt" class="texto-secundario" data-testid="contador-alt-hero"
              >{{ altHero.length }}/{{ LIMITES.alt.max }}</small
            >
            <small v-if="erroresHero.de('alt')" class="campo__error" data-testid="error-alt-hero">{{
              erroresHero.de('alt')
            }}</small>
          </div>
          <SubirImagen
            uso="hero"
            ruta="/home/hero"
            metodo="PUT"
            etiqueta="Archivo de la imagen principal"
            :campos="{ alt: altHero.trim() }"
            :antes-de-subir="validarAltHero"
            :leer-dimensiones="props.leerDimensiones"
            @subida="heroSubido"
            @error="heroRechazado"
          />
          <Message v-if="exitoHero" severity="success" data-testid="exito-hero">{{
            exitoHero
          }}</Message>
        </section>
      </div>

      <figure class="home-contenido__previa" aria-label="Vista previa del inicio del sitio">
        <figcaption class="texto-secundario">Vista previa</figcaption>
        <div
          class="hero-previa"
          :class="{ 'hero-previa--sin-imagen': !fondoPrevia }"
          data-testid="previa-hero"
        >
          <img
            v-if="fondoPrevia"
            :src="fondoPrevia"
            :alt="home.heroImageAlt ?? ''"
            class="hero-previa__imagen"
            data-testid="previa-imagen"
          />
          <div class="hero-previa__texto">
            <p class="hero-previa__titulo" data-testid="previa-titulo">{{ datos.title }}</p>
            <p class="hero-previa__objetivo" data-testid="previa-objetivo">
              {{ datos.objective }}
            </p>
          </div>
        </div>
      </figure>
    </div>
  </section>
</template>

<style scoped>
.home-contenido__cuerpo {
  display: grid;
  gap: 1.5rem;
  grid-template-columns: repeat(auto-fit, minmax(20rem, 1fr));
  align-items: start;
}

.home-contenido__editor,
.home-contenido__form,
.home-contenido__hero {
  display: grid;
  gap: 1rem;
}

.home-contenido__hero h2 {
  margin: 0;
  font-size: 1.1rem;
}

.campo {
  display: grid;
  gap: 0.25rem;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}

.home-contenido__botones {
  display: flex;
  gap: 0.5rem;
}

.home-contenido__previa {
  margin: 0;
  display: grid;
  gap: 0.5rem;
  position: sticky;
  top: 4.5rem;
}

/* Igual que InicioHero.vue del sitio público: imagen de fondo con el texto encima, abajo. */
.hero-previa {
  position: relative;
  display: grid;
  overflow: hidden;
  border-radius: 0.75rem;
  border: 1px solid var(--p-content-border-color);
  min-height: 14rem;
}

.hero-previa__imagen {
  grid-area: 1 / 1;
  width: 100%;
  height: 100%;
  max-height: 22rem;
  object-fit: cover;
}

.hero-previa__texto {
  grid-area: 1 / 1;
  align-self: end;
  padding: 1.5rem;
  color: #fff;
  text-shadow: 0 1px 3px rgb(0 0 0 / 0.6);
}

.hero-previa--sin-imagen {
  background: var(--primary);
  color: var(--on-primary);
}

.hero-previa--sin-imagen .hero-previa__texto {
  color: var(--on-primary);
  text-shadow: none;
}

.hero-previa__titulo {
  margin: 0 0 0.5rem;
  font-size: clamp(1.4rem, 3vw, 2rem);
  font-weight: 700;
  line-height: 1.15;
  overflow-wrap: anywhere;
}

.hero-previa__objetivo {
  margin: 0;
  max-width: 60ch;
  font-size: 1rem;
  overflow-wrap: anywhere;
  white-space: pre-line;
}
</style>
