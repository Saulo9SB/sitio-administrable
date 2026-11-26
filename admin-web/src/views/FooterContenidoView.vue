<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable, { type DataTableRowReorderEvent } from 'primevue/datatable'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Tag from 'primevue/tag'
import Textarea from 'primevue/textarea'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ConfirmarAccion from '@/components/comunes/ConfirmarAccion.vue'
import ModificadoPor from '@/components/comunes/ModificadoPor.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import SubirImagen from '@/components/comunes/SubirImagen.vue'
import { urlArchivo, type Dimensiones } from '@/components/comunes/imagenes'
import FormularioRed from '@/components/footer/FormularioRed.vue'
import VistaPreviaFooter from '@/components/footer/VistaPreviaFooter.vue'
import {
  AVISO_DOMINIO,
  dominioCoincide,
  iconoRed,
  MAX_REDES,
  nombreRed,
  type RedSocialApi,
} from '@/components/footer/redes'

/**
 * ADM-018: editor del footer del sitio público con vista previa.
 * - Campos fijos (incluido el aviso de privacidad) con GET/PUT /footer (API-026); los errores van
 *   junto a su campo y en el resumen. Vacío = no se muestra en el sitio.
 * - Logo con PUT /footer/logo (API-028, multipart `archivo` + `alt`; PNG, WebP o SVG de hasta 1 MB).
 * - Redes con /footer/social-links (API-027): alta, edición, borrado y orden (arrastrar o
 *   subir/bajar). Máximo 10 (RN-22): con 10, "Agregar red" se deshabilita y se explica por qué.
 *   Si la URL no es del dominio de la red se advierte (RN-21), sin impedir guardar, igual que la API.
 * - La vista previa imita PieDePagina.vue del sitio público y sigue lo que se escribe.
 */
const props = defineProps<{
  /** Lector de dimensiones de la imagen (para pruebas). */
  leerDimensiones?: (archivo: Blob) => Promise<Dimensiones>
}>()

/** Respuesta de `GET/PUT /footer` (FooterResponse). */
interface FooterApi {
  logoImageKey: string | null
  logoAlt: string | null
  tagline: string | null
  phone: string | null
  email: string | null
  address: string | null
  mapsUrl: string | null
  whatsappNumber: string | null
  whatsappMessage: string | null
  businessHours: string | null
  copyrightName: string | null
  privacyNotice: string | null
  modificado: { updatedAt: string; updatedBy: string }
}

/** Respuesta de `PUT /footer/logo` (LogoResponse). */
interface LogoApi {
  clave: string
  alt: string
  formato: string
}

const CAMPOS = [
  'tagline',
  'phone',
  'email',
  'address',
  'mapsUrl',
  'whatsappNumber',
  'whatsappMessage',
  'businessHours',
  'copyrightName',
  'privacyNotice',
] as const
type Campo = (typeof CAMPOS)[number]
type Datos = Record<Campo, string>

/** Máximos de la API (FooterSettings). Teléfono y WhatsApp admiten espacios, guiones y "+". */
// En el script: un "//" literal en un atributo del template confunde a vue-tsc.
const EJEMPLO_MAPA = 'https://maps.google.com/…'

const MAXIMOS: Record<Campo, number> = {
  tagline: 160,
  phone: 20,
  email: 254,
  address: 200,
  mapsUrl: 500,
  whatsappNumber: 24,
  whatsappMessage: 200,
  businessHours: 200,
  copyrightName: 120,
  privacyNotice: 50000,
}

const ALT = { min: 5, max: 150 } as const

const etiquetas: Record<Campo, string> = {
  tagline: 'Frase',
  phone: 'Teléfono',
  email: 'Correo',
  address: 'Dirección',
  mapsUrl: 'Enlace de mapa',
  whatsappNumber: 'WhatsApp',
  whatsappMessage: 'Mensaje de WhatsApp',
  businessHours: 'Horario',
  copyrightName: 'Nombre del copyright',
  privacyNotice: 'Aviso de privacidad',
}

const vacios = (): Datos => Object.fromEntries(CAMPOS.map((c) => [c, ''])) as unknown as Datos

const form = useErroresFormulario()
const footer = ref<FooterApi>()
const datos = ref<Datos>(vacios())
const cargando = ref(true)
const guardando = ref(false)
const exito = ref('')

const sucio = computed(
  () => !!footer.value && CAMPOS.some((c) => datos.value[c] !== (footer.value![c] ?? '')),
)

onMounted(async () => {
  try {
    const [f, r] = await Promise.all([
      api<FooterApi>('/footer'),
      api<RedSocialApi[]>('/footer/social-links'),
    ])
    restablecer(f)
    redes.value = r
  } catch (e) {
    form.capturar(e)
  } finally {
    cargando.value = false
  }
})

function restablecer(f: FooterApi) {
  footer.value = f
  datos.value = Object.fromEntries(CAMPOS.map((c) => [c, f[c] ?? ''])) as unknown as Datos
  altLogo.value = f.logoAlt ?? ''
}

const digitos = (v: string) => v.replace(/\D/g, '')

/** Mismas reglas y mensajes que ActualizarFooterValidator, para ver un solo mensaje. */
function validarLocal(): boolean {
  form.limpiar()
  const d = datos.value
  for (const campo of CAMPOS) {
    if (d[campo].trim().length > MAXIMOS[campo])
      form.fijar(campo, `Máximo ${MAXIMOS[campo]} caracteres.`)
  }
  const telefono = digitos(d.phone)
  if (d.phone.trim() && !/^\d{10}$/.test(telefono))
    form.fijar('phone', 'El teléfono debe tener 10 dígitos.')
  const correo = d.email.trim()
  if (correo && !/^[^@\s]+@[^@\s]+$/.test(correo)) form.fijar('email', 'El correo no es válido.')
  const mapa = d.mapsUrl.trim()
  if (mapa && !esHttps(mapa))
    form.fijar('mapsUrl', 'Debe ser una dirección que empiece con https://.')
  const whatsapp = digitos(d.whatsappNumber)
  if (d.whatsappNumber.trim() && !/^[1-9]\d{10,14}$/.test(whatsapp))
    form.fijar(
      'whatsappNumber',
      'El WhatsApp va con código de país: 11 a 15 dígitos (52 + 10 en México).',
    )
  if (d.whatsappMessage.trim() && !whatsapp)
    form.fijar('whatsappMessage', 'El mensaje de WhatsApp necesita un número.')
  return !form.hayErrores.value
}

function esHttps(url: string): boolean {
  try {
    return new URL(url).protocol === 'https:'
  } catch {
    return false
  }
}

async function guardar() {
  exito.value = ''
  if (!validarLocal()) return
  guardando.value = true
  try {
    const body = Object.fromEntries(CAMPOS.map((c) => [c, datos.value[c].trim() || null]))
    const nuevo = await api<FooterApi>('/footer', { method: 'PUT', body })
    footer.value = nuevo
    datos.value = Object.fromEntries(CAMPOS.map((c) => [c, nuevo[c] ?? ''])) as unknown as Datos
    exito.value = 'Guardamos el footer. El sitio público lo mostrará en unos minutos.'
  } catch (e) {
    form.capturar(e)
  } finally {
    guardando.value = false
  }
}

function descartar() {
  if (!footer.value) return
  const actual = footer.value
  datos.value = Object.fromEntries(CAMPOS.map((c) => [c, actual[c] ?? ''])) as unknown as Datos
  form.limpiar()
}

// ---- Logo (API-028)
const erroresLogo = useErroresFormulario()
const altLogo = ref('')
const exitoLogo = ref('')

const logoPrevia = computed(() =>
  footer.value?.logoImageKey
    ? { url: urlArchivo(footer.value.logoImageKey), alt: footer.value.logoAlt ?? '' }
    : null,
)

/** Antes de subir el logo: el alt es obligatorio (5 a 150 caracteres, como la API). */
function validarAltLogo(): boolean {
  erroresLogo.limpiar()
  exitoLogo.value = ''
  const alt = altLogo.value.trim()
  if (!alt) erroresLogo.fijar('alt', 'El texto alternativo es obligatorio.')
  else if (alt.length < ALT.min || alt.length > ALT.max)
    erroresLogo.fijar(
      'alt',
      `El texto alternativo debe tener de ${ALT.min} a ${ALT.max} caracteres.`,
    )
  return !erroresLogo.hayErrores.value
}

function logoSubido(respuesta: unknown) {
  const logo = respuesta as LogoApi
  // Solo cambia el logo: los campos que se están editando se conservan.
  if (footer.value) footer.value = { ...footer.value, logoImageKey: logo.clave, logoAlt: logo.alt }
  altLogo.value = logo.alt
  exitoLogo.value = 'Guardamos el logo del footer.'
}

function logoRechazado(_mensaje: string, campos?: Record<string, string[]>) {
  exitoLogo.value = ''
  const alt = campos?.alt?.[0]
  if (alt) erroresLogo.fijar('alt', alt)
}

// ---- Redes sociales (API-027)
const redes = ref<RedSocialApi[]>([])
const erroresRedes = useErroresFormulario()
const avisoRedes = ref('')
const llenas = computed(() => redes.value.length >= MAX_REDES)
const redesVisibles = computed(() => redes.value.filter((r) => r.isVisible))

async function cargarRedes() {
  try {
    redes.value = await api<RedSocialApi[]>('/footer/social-links')
  } catch (e) {
    erroresRedes.capturar(e)
  }
}

const dialogo = ref(false)
const editando = ref<RedSocialApi>()
/** Redes ya usadas: solo "otra" se repite (ux_social_link_network). */
const usadas = computed(
  () => new Set(redes.value.filter((r) => r.network !== 'otra').map((r) => r.network)),
)

function abrirRed(existente?: RedSocialApi) {
  if (!existente && llenas.value) return
  editando.value = existente
  avisoRedes.value = ''
  dialogo.value = true
}

async function alGuardarRed(guardada: RedSocialApi) {
  if (guardada?.avisos?.includes(AVISO_DOMINIO))
    avisoRedes.value = `Guardamos ${nombreRed(guardada.network, guardada.label)}, pero su dirección no parece de esa red. Revísala.`
  await cargarRedes()
}

async function alFallarRed(e: unknown) {
  erroresRedes.capturar(e)
  await cargarRedes()
}

// ---- Borrar
const confirmar = ref(false)
const porBorrar = ref<RedSocialApi>()

function pedirBorrar(r: RedSocialApi) {
  porBorrar.value = r
  confirmar.value = true
}

async function borrar() {
  const r = porBorrar.value
  confirmar.value = false
  if (!r) return
  erroresRedes.limpiar()
  try {
    await api(`/footer/social-links/${r.id}`, { method: 'DELETE' })
    await cargarRedes()
  } catch (e) {
    erroresRedes.capturar(e)
  }
}

// ---- Orden: arrastrar o subir/bajar; se guarda la lista completa.
async function guardarOrden(nuevas: RedSocialApi[]) {
  const anterior = redes.value
  redes.value = nuevas
  erroresRedes.limpiar()
  try {
    redes.value = await api<RedSocialApi[]>('/footer/social-links/order', {
      method: 'PUT',
      body: { ids: nuevas.map((r) => r.id) },
    })
  } catch (e) {
    redes.value = anterior
    erroresRedes.capturar(e)
  }
}

function mover(indice: number, delta: -1 | 1) {
  const destino = indice + delta
  if (destino < 0 || destino >= redes.value.length) return
  const copia = [...redes.value]
  ;[copia[indice], copia[destino]] = [copia[destino]!, copia[indice]!]
  void guardarOrden(copia)
}

function alReordenar(e: DataTableRowReorderEvent) {
  void guardarOrden(e.value as RedSocialApi[])
}
</script>

<template>
  <section class="vista footer-contenido">
    <h1>Footer</h1>
    <p class="texto-secundario">
      El pie de todas las páginas del sitio: logo, datos de contacto, redes sociales y aviso de
      privacidad. Lo que dejes vacío no se muestra.
    </p>
    <ModificadoPor :modificado="footer?.modificado" />

    <ResumenErrores
      :errores="form.resumen.value"
      :general="form.general.value"
      :reintentar="form.reintentar.value"
      :etiquetas="etiquetas"
    />
    <Message v-if="exito" severity="success" data-testid="exito">{{ exito }}</Message>

    <p v-if="cargando">Cargando…</p>

    <div v-else-if="footer" class="footer-contenido__cuerpo">
      <div class="footer-contenido__editor">
        <form class="footer-contenido__form" novalidate @submit.prevent="guardar">
          <div class="campo">
            <label for="campo-tagline">Frase</label>
            <InputText
              id="campo-tagline"
              v-model="datos.tagline"
              :maxlength="MAXIMOS.tagline"
              :invalid="!!form.de('tagline')"
              data-testid="tagline"
            />
            <small v-if="form.de('tagline')" class="campo__error" data-testid="error-tagline">{{
              form.de('tagline')
            }}</small>
          </div>

          <div class="footer-contenido__fila">
            <div class="campo">
              <label for="campo-phone">Teléfono</label>
              <InputText
                id="campo-phone"
                v-model="datos.phone"
                inputmode="tel"
                :maxlength="MAXIMOS.phone"
                :invalid="!!form.de('phone')"
                aria-describedby="ayuda-phone"
                data-testid="phone"
              />
              <small id="ayuda-phone" class="texto-secundario">10 dígitos.</small>
              <small v-if="form.de('phone')" class="campo__error" data-testid="error-phone">{{
                form.de('phone')
              }}</small>
            </div>

            <div class="campo">
              <label for="campo-email">Correo</label>
              <InputText
                id="campo-email"
                v-model="datos.email"
                type="email"
                :maxlength="MAXIMOS.email"
                :invalid="!!form.de('email')"
                data-testid="email"
              />
              <small v-if="form.de('email')" class="campo__error" data-testid="error-email">{{
                form.de('email')
              }}</small>
            </div>
          </div>

          <div class="campo">
            <label for="campo-address">Dirección</label>
            <InputText
              id="campo-address"
              v-model="datos.address"
              :maxlength="MAXIMOS.address"
              :invalid="!!form.de('address')"
              data-testid="address"
            />
            <small v-if="form.de('address')" class="campo__error" data-testid="error-address">{{
              form.de('address')
            }}</small>
          </div>

          <div class="campo">
            <label for="campo-mapsUrl">Enlace de mapa</label>
            <InputText
              id="campo-mapsUrl"
              v-model="datos.mapsUrl"
              type="url"
              :placeholder="EJEMPLO_MAPA"
              :maxlength="MAXIMOS.mapsUrl"
              :invalid="!!form.de('mapsUrl')"
              data-testid="mapsUrl"
            />
            <small v-if="form.de('mapsUrl')" class="campo__error" data-testid="error-mapsUrl">{{
              form.de('mapsUrl')
            }}</small>
          </div>

          <div class="footer-contenido__fila">
            <div class="campo">
              <label for="campo-whatsappNumber">WhatsApp</label>
              <InputText
                id="campo-whatsappNumber"
                v-model="datos.whatsappNumber"
                inputmode="tel"
                :maxlength="MAXIMOS.whatsappNumber"
                :invalid="!!form.de('whatsappNumber')"
                aria-describedby="ayuda-whatsapp"
                data-testid="whatsappNumber"
              />
              <small id="ayuda-whatsapp" class="texto-secundario"
                >Con código de país, p. ej. 52 477 123 4567.</small
              >
              <small
                v-if="form.de('whatsappNumber')"
                class="campo__error"
                data-testid="error-whatsappNumber"
                >{{ form.de('whatsappNumber') }}</small
              >
            </div>

            <div class="campo">
              <label for="campo-businessHours">Horario</label>
              <InputText
                id="campo-businessHours"
                v-model="datos.businessHours"
                :maxlength="MAXIMOS.businessHours"
                :invalid="!!form.de('businessHours')"
                data-testid="businessHours"
              />
              <small
                v-if="form.de('businessHours')"
                class="campo__error"
                data-testid="error-businessHours"
                >{{ form.de('businessHours') }}</small
              >
            </div>
          </div>

          <div class="campo">
            <label for="campo-whatsappMessage">Mensaje de WhatsApp</label>
            <InputText
              id="campo-whatsappMessage"
              v-model="datos.whatsappMessage"
              :maxlength="MAXIMOS.whatsappMessage"
              :invalid="!!form.de('whatsappMessage')"
              aria-describedby="ayuda-whatsappMessage"
              data-testid="whatsappMessage"
            />
            <small id="ayuda-whatsappMessage" class="texto-secundario"
              >Texto que aparece escrito al abrir el chat.</small
            >
            <small
              v-if="form.de('whatsappMessage')"
              class="campo__error"
              data-testid="error-whatsappMessage"
              >{{ form.de('whatsappMessage') }}</small
            >
          </div>

          <div class="campo">
            <label for="campo-copyrightName">Nombre del copyright</label>
            <InputText
              id="campo-copyrightName"
              v-model="datos.copyrightName"
              :maxlength="MAXIMOS.copyrightName"
              :invalid="!!form.de('copyrightName')"
              aria-describedby="ayuda-copyrightName"
              data-testid="copyrightName"
            />
            <small id="ayuda-copyrightName" class="texto-secundario"
              >Vacío: se usa el nombre comercial. El año se pone solo.</small
            >
            <small
              v-if="form.de('copyrightName')"
              class="campo__error"
              data-testid="error-copyrightName"
              >{{ form.de('copyrightName') }}</small
            >
          </div>

          <div class="campo">
            <label for="campo-privacyNotice">Aviso de privacidad</label>
            <Textarea
              id="campo-privacyNotice"
              v-model="datos.privacyNotice"
              :maxlength="MAXIMOS.privacyNotice"
              :invalid="!!form.de('privacyNotice')"
              rows="6"
              aria-describedby="ayuda-privacyNotice"
              data-testid="privacyNotice"
            />
            <small id="ayuda-privacyNotice" class="texto-secundario"
              >Se publica en /aviso-de-privacidad y el footer enlaza a él. Vacío: no hay
              enlace.</small
            >
            <small
              v-if="form.de('privacyNotice')"
              class="campo__error"
              data-testid="error-privacyNotice"
              >{{ form.de('privacyNotice') }}</small
            >
          </div>

          <div class="footer-contenido__botones">
            <Button
              type="submit"
              label="Guardar datos"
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

        <section class="footer-contenido__bloque" aria-labelledby="titulo-logo">
          <h2 id="titulo-logo">Logo del footer</h2>
          <div class="campo">
            <label for="campo-logo.alt">Texto alternativo del logo</label>
            <InputText
              id="campo-logo.alt"
              v-model="altLogo"
              :maxlength="ALT.max"
              :invalid="!!erroresLogo.de('alt')"
              data-testid="alt-logo"
            />
            <small v-if="erroresLogo.de('alt')" class="campo__error" data-testid="error-alt-logo">{{
              erroresLogo.de('alt')
            }}</small>
          </div>
          <SubirImagen
            uso="logo"
            ruta="/footer/logo"
            metodo="PUT"
            etiqueta="Archivo del logo"
            :campos="{ alt: altLogo.trim() }"
            :antes-de-subir="validarAltLogo"
            :leer-dimensiones="props.leerDimensiones"
            @subida="logoSubido"
            @error="logoRechazado"
          />
          <Message v-if="exitoLogo" severity="success" data-testid="exito-logo">{{
            exitoLogo
          }}</Message>
        </section>

        <section class="footer-contenido__bloque" aria-labelledby="titulo-redes">
          <header class="footer-contenido__encabezado">
            <h2 id="titulo-redes">Redes sociales</h2>
            <Button
              label="Agregar red"
              icon="pi pi-plus"
              :disabled="llenas"
              aria-describedby="limite-redes"
              data-testid="agregar-red"
              @click="abrirRed()"
            />
          </header>
          <small id="limite-redes" class="texto-secundario" data-testid="limite-redes">
            <template v-if="llenas"
              >Llegaste al máximo de {{ MAX_REDES }} redes. Elimina una para agregar otra.</template
            >
            <template v-else
              >{{ redes.length }} de {{ MAX_REDES }} redes. Arrastra o usa las flechas para
              ordenarlas.</template
            >
          </small>

          <ResumenErrores
            :errores="[]"
            :general="erroresRedes.general.value"
            :reintentar="erroresRedes.reintentar.value ? cargarRedes : undefined"
          />
          <Message v-if="avisoRedes" severity="warn" data-testid="aviso-redes">{{
            avisoRedes
          }}</Message>

          <p v-if="redes.length === 0" class="texto-secundario" data-testid="sin-redes">
            Aún no hay redes sociales en el footer.
          </p>
          <DataTable
            v-else
            :value="redes"
            data-key="id"
            reorderable-rows
            data-testid="tabla-redes"
            @row-reorder="alReordenar"
          >
            <Column
              row-reorder
              header-style="width: 3rem"
              :pt="{ rowReorderIcon: { 'aria-label': 'Arrastrar para ordenar' } }"
            />
            <Column header="Red">
              <template #body="{ data }">
                <span class="footer-contenido__red">
                  <i :class="iconoRed(data.network)" aria-hidden="true" />
                  {{ nombreRed(data.network, data.label) }}
                </span>
              </template>
            </Column>
            <Column header="Dirección">
              <template #body="{ data }">
                <span class="footer-contenido__url">{{ data.url }}</span>
                <small
                  v-if="!dominioCoincide(data.network, data.url)"
                  class="campo__aviso"
                  :data-testid="`aviso-dominio-${data.id}`"
                >
                  <i class="pi pi-exclamation-triangle" aria-hidden="true" />
                  No parece de {{ nombreRed(data.network, null) }}.
                </small>
              </template>
            </Column>
            <Column header="Estado">
              <template #body="{ data }">
                <Tag
                  :value="data.isVisible ? 'Visible' : 'Oculta'"
                  :severity="data.isVisible ? 'success' : 'secondary'"
                />
              </template>
            </Column>
            <Column header="Acciones">
              <template #body="{ data, index }">
                <div class="footer-contenido__acciones">
                  <Button
                    icon="pi pi-arrow-up"
                    text
                    rounded
                    :aria-label="`Subir ${nombreRed(data.network, data.label)}`"
                    :disabled="index === 0"
                    :data-testid="`subir-${data.id}`"
                    @click="mover(index, -1)"
                  />
                  <Button
                    icon="pi pi-arrow-down"
                    text
                    rounded
                    :aria-label="`Bajar ${nombreRed(data.network, data.label)}`"
                    :disabled="index === redes.length - 1"
                    :data-testid="`bajar-${data.id}`"
                    @click="mover(index, 1)"
                  />
                  <Button
                    icon="pi pi-pencil"
                    text
                    rounded
                    :aria-label="`Editar ${nombreRed(data.network, data.label)}`"
                    :data-testid="`editar-${data.id}`"
                    @click="abrirRed(data)"
                  />
                  <Button
                    icon="pi pi-trash"
                    text
                    rounded
                    severity="danger"
                    :aria-label="`Eliminar ${nombreRed(data.network, data.label)}`"
                    :data-testid="`eliminar-${data.id}`"
                    @click="pedirBorrar(data)"
                  />
                </div>
              </template>
            </Column>
          </DataTable>
        </section>
      </div>

      <figure class="footer-contenido__previa" aria-label="Vista previa del footer del sitio">
        <figcaption class="texto-secundario">Vista previa</figcaption>
        <VistaPreviaFooter
          :datos="datos"
          :logo="logoPrevia"
          :redes="redesVisibles"
          nombre="Nombre comercial"
        />
      </figure>
    </div>

    <FormularioRed
      v-model:visible="dialogo"
      :editando="editando"
      :usadas="usadas"
      @guardada="alGuardarRed"
      @fallo="alFallarRed"
    />

    <ConfirmarAccion
      v-model:visible="confirmar"
      :titulo="`¿Eliminar ${porBorrar ? nombreRed(porBorrar.network, porBorrar.label) : 'la red'}?`"
      mensaje="Dejará de mostrarse en el footer del sitio. Las demás redes conservan su orden."
      accion="Eliminar red"
      @confirmar="borrar"
    />
  </section>
</template>

<style scoped>
.footer-contenido__cuerpo {
  display: grid;
  gap: 1.5rem;
  grid-template-columns: repeat(auto-fit, minmax(22rem, 1fr));
  align-items: start;
}

.footer-contenido__editor,
.footer-contenido__form,
.footer-contenido__bloque {
  display: grid;
  gap: 1rem;
}

.footer-contenido__bloque h2 {
  margin: 0;
  font-size: 1.1rem;
}

.footer-contenido__fila {
  display: grid;
  gap: 1rem;
  grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr));
}

.footer-contenido__encabezado {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 1rem;
  flex-wrap: wrap;
}

.campo {
  display: grid;
  gap: 0.25rem;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}

.campo__aviso {
  display: flex;
  gap: 0.375rem;
  align-items: baseline;
  color: var(--p-amber-800, #7a4b00);
}

.footer-contenido__botones {
  display: flex;
  gap: 0.5rem;
}

.footer-contenido__acciones,
.footer-contenido__red {
  display: flex;
  align-items: center;
  gap: 0.375rem;
}

.footer-contenido__url {
  display: block;
  overflow-wrap: anywhere;
}

.footer-contenido__previa {
  margin: 0;
  display: grid;
  gap: 0.5rem;
  position: sticky;
  top: 4.5rem;
}
</style>
