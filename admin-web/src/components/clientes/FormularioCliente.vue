<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'
import Tab from 'primevue/tab'
import TabList from 'primevue/tablist'
import TabPanel from 'primevue/tabpanel'
import TabPanels from 'primevue/tabpanels'
import Tabs from 'primevue/tabs'
import Tag from 'primevue/tag'

import { ApiError, api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import { errorRfc, type TipoPersona } from '@/auth/validaciones'
import SelectorCodigoPostal, {
  type Domicilio,
} from '@/components/catalogos/SelectorCodigoPostal.vue'
import ModificadoPor from '@/components/comunes/ModificadoPor.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'

/**
 * ADM-036: alta y edición de un cliente (API-061, doc 05 §2 y §11) en pestañas. El cliente
 * genérico bloquea datos fiscales y domicilio (la API pone los datos fijos). Régimen fiscal y uso
 * CFDI dependen del tipo de persona (y el uso, del régimen), como en la empresa (ADM-009). Los 409
 * de RFC o teléfono repetido se muestran junto a su campo.
 */
export interface ContactoCliente {
  id: string
  nombre: string
  telefono: string | null
  correo: string | null
  recibeFacturas: boolean
  esPrincipal: boolean
  estado: string
  activo: boolean
}

export interface ClienteDetalle {
  id: string
  telefono: string
  nombre: string
  esGenerico: boolean
  tipoVentaId: string
  tipoPersona: TipoPersona | null
  rfc: string | null
  razonSocial: string | null
  regimenCapitalId: string | null
  regimenFiscal: string | null
  usoCfdi: string | null
  calle: string | null
  noExterior: string | null
  noInterior: string | null
  colonia: string | null
  ciudad: string | null
  estado: string | null
  codigoPostal: string | null
  pais: string
  activo: boolean
  datosPorRevisar: boolean
  contactos: ContactoCliente[]
  modificado: { updatedAt: string; updatedBy: string }
}

interface Opcion {
  clave: string
  descripcion: string
}
interface TipoVenta {
  id: string
  nombre: string
  activo: boolean
  porOmision: boolean
}
type Pestana = 'identificacion' | 'fiscales' | 'domicilio' | 'contactos'

const visible = defineModel<boolean>('visible', { required: true })
const props = defineProps<{ cliente: ClienteDetalle | null }>()
const emit = defineEmits<{ guardado: [] }>()

const form = useErroresFormulario()
const guardando = ref(false)
const aviso = ref('')
const pestana = ref<Pestana>('identificacion')

const regimenes = ref<Opcion[]>([])
const usos = ref<Opcion[]>([])
const capitales = ref<{ id: string; abreviatura: string }[]>([])
const tiposVenta = ref<TipoVenta[]>([])

const vacio = () => ({
  telefono: '',
  nombre: '',
  esGenerico: false,
  tipoVentaId: '',
  tipoPersona: '' as TipoPersona | '',
  rfc: '',
  razonSocial: '',
  regimenCapitalId: null as string | null,
  regimenFiscal: '',
  usoCfdi: '',
  calle: '',
  noExterior: '',
  noInterior: '',
  pais: 'MEX',
  activo: true,
})
const datos = ref(vacio())
const domicilio = ref<Domicilio>({ codigoPostal: '', colonia: '', ciudad: '', estado: '' })

const tipos = [
  { valor: 'moral', etiqueta: 'Persona moral' },
  { valor: 'fisica', etiqueta: 'Persona física' },
]
const estatus = [
  { valor: true, etiqueta: 'Activo' },
  { valor: false, etiqueta: 'Inactivo' },
]

/** Como la API: quita espacios, guiones, paréntesis y la lada +52; deben quedar 10 dígitos. */
const normalizarTelefono = (valor: string) =>
  valor.replace(/[\s\-()]/g, '').replace(/^\+?52(?=\d{10}$)/, '')

const errorTelefonoVivo = computed(() => {
  const t = datos.value.telefono
  return t && !/^\d{10}$/.test(normalizarTelefono(t)) ? 'Debe tener 10 dígitos.' : undefined
})
const errorRfcVivo = computed(() =>
  !datos.value.esGenerico && datos.value.rfc
    ? errorRfc(datos.value.rfc, datos.value.tipoPersona)
    : undefined,
)
const fiscalBloqueado = computed(() => datos.value.esGenerico)

/** Carga catálogos (una vez) y el cliente al abrir el diálogo. */
watch(visible, async (abierto) => {
  if (!abierto) return
  form.limpiar()
  aviso.value = ''
  pestana.value = 'identificacion'
  const c = props.cliente
  datos.value = c
    ? {
        telefono: c.telefono,
        nombre: c.nombre,
        esGenerico: c.esGenerico,
        tipoVentaId: c.tipoVentaId,
        tipoPersona: c.tipoPersona ?? '',
        rfc: c.rfc ?? '',
        razonSocial: c.razonSocial ?? '',
        regimenCapitalId: c.regimenCapitalId,
        regimenFiscal: c.regimenFiscal ?? '',
        usoCfdi: c.usoCfdi ?? '',
        calle: c.calle ?? '',
        noExterior: c.noExterior ?? '',
        noInterior: c.noInterior ?? '',
        pais: c.pais,
        activo: c.activo,
      }
    : vacio()
  domicilio.value = {
    codigoPostal: c?.codigoPostal ?? '',
    colonia: c?.colonia ?? '',
    ciudad: c?.ciudad ?? '',
    estado: c?.estado ?? '',
  }
  try {
    if (tiposVenta.value.length === 0) tiposVenta.value = await api<TipoVenta[]>('/sale-types')
    if (capitales.value.length === 0)
      capitales.value = await api('/catalogos/regimen-capital?activo=true')
    if (!c) datos.value.tipoVentaId = tiposVenta.value.find((t) => t.porOmision)?.id ?? ''
  } catch (e) {
    form.capturar(e)
  }
})

const tiposVentaActivos = computed(() =>
  tiposVenta.value.filter((t) => t.activo || t.id === datos.value.tipoVentaId),
)

watch(
  () => datos.value.tipoPersona,
  async (tipo, anterior) => {
    if (!tipo) return
    regimenes.value = await api<Opcion[]>(`/catalogos/sat/regimen-fiscal?tipoPersona=${tipo}`)
    if (!regimenes.value.some((r) => r.clave === datos.value.regimenFiscal))
      datos.value.regimenFiscal = ''
    if (tipo === 'fisica' && datos.value.regimenCapitalId) {
      datos.value.regimenCapitalId = null
      if (anterior) aviso.value = 'Una persona física no lleva régimen capital: lo quitamos.'
    }
  },
)

watch(
  () => [datos.value.tipoPersona, datos.value.regimenFiscal] as const,
  async ([tipo, regimen]) => {
    if (!tipo) return
    usos.value = await api<Opcion[]>(
      `/catalogos/sat/uso-cfdi?tipoPersona=${tipo}${regimen ? `&regimen=${regimen}` : ''}`,
    )
    if (!usos.value.some((u) => u.clave === datos.value.usoCfdi)) datos.value.usoCfdi = ''
  },
)

watch(
  () => datos.value.rfc,
  (v) => (datos.value.rfc = v.toUpperCase()),
)
watch(
  () => datos.value.razonSocial,
  (v) => (datos.value.razonSocial = v.toUpperCase()),
)
// Al marcar genérico, una pestaña bloqueada no puede quedar abierta.
watch(fiscalBloqueado, (bloqueado) => {
  if (bloqueado && (pestana.value === 'fiscales' || pestana.value === 'domicilio'))
    pestana.value = 'identificacion'
})

const nulo = (v: string) => v.trim() || null

async function guardar() {
  form.limpiar()
  if (errorTelefonoVivo.value) form.fijar('telefono', errorTelefonoVivo.value)
  if (errorRfcVivo.value) form.fijar('rfc', errorRfcVivo.value)
  if (form.hayErrores.value) return

  const d = datos.value
  const generico = d.esGenerico
  const body = {
    telefono: normalizarTelefono(d.telefono),
    nombre: d.nombre.trim(),
    esGenerico: generico,
    tipoVentaId: d.tipoVentaId || null,
    activo: d.activo,
    // El genérico no manda datos fiscales: la API pone los fijos (doc 05 §3).
    tipoPersona: generico ? null : d.tipoPersona || null,
    rfc: generico ? null : nulo(d.rfc),
    razonSocial: generico ? null : nulo(d.razonSocial),
    regimenCapitalId: generico || d.tipoPersona !== 'moral' ? null : d.regimenCapitalId,
    regimenFiscal: generico ? null : d.regimenFiscal || null,
    usoCfdi: generico ? null : d.usoCfdi || null,
    calle: generico ? null : nulo(d.calle),
    noExterior: generico ? null : nulo(d.noExterior),
    noInterior: generico ? null : nulo(d.noInterior),
    colonia: generico ? null : nulo(domicilio.value.colonia),
    ciudad: generico ? null : nulo(domicilio.value.ciudad),
    estado: generico ? null : nulo(domicilio.value.estado),
    codigoPostal: generico ? null : nulo(domicilio.value.codigoPostal),
    pais: d.pais,
  }

  guardando.value = true
  try {
    if (props.cliente) await api(`/customers/${props.cliente.id}`, { method: 'PUT', body })
    else await api('/customers', { method: 'POST', body })
    visible.value = false
    emit('guardado')
  } catch (e) {
    if (e instanceof ApiError && e.code === 'rfc_duplicado') {
      form.fijar('rfc', e.message)
      pestana.value = 'fiscales'
    } else if (e instanceof ApiError && e.code === 'telefono_duplicado') {
      form.fijar('telefono', e.message)
      pestana.value = 'identificacion'
    } else {
      form.capturar(e)
    }
  } finally {
    guardando.value = false
  }
}

async function confirmarFiscales() {
  if (!props.cliente) return
  form.limpiar()
  guardando.value = true
  try {
    await api(`/customers/${props.cliente.id}/confirm-fiscal`, { method: 'POST' })
    visible.value = false
    emit('guardado')
  } catch (e) {
    form.capturar(e)
  } finally {
    guardando.value = false
  }
}

const etiquetas = {
  telefono: 'Teléfono',
  nombre: 'Nombre',
  tipoVentaId: 'Tipo de venta',
  tipoPersona: 'Tipo de persona',
  rfc: 'RFC',
  razonSocial: 'Razón social',
  regimenCapitalId: 'Régimen capital',
  regimenFiscal: 'Régimen fiscal',
  usoCfdi: 'Uso CFDI',
  calle: 'Calle',
  noExterior: 'No. exterior',
  noInterior: 'No. interior',
  colonia: 'Colonia',
  ciudad: 'Ciudad',
  estado: 'Estado',
  codigoPostal: 'C.P.',
  pais: 'País',
}
const severidadContacto = (estado: string) =>
  estado === 'aprobado' ? 'success' : estado === 'pendiente' ? 'warn' : 'secondary'
</script>

<template>
  <Dialog
    v-model:visible="visible"
    modal
    :header="cliente ? 'Editar cliente' : 'Nuevo cliente'"
    class="formulario-cliente"
    :pt="{ root: { 'data-testid': 'formulario-cliente' } }"
  >
    <ModificadoPor v-if="cliente" :modificado="cliente.modificado" />
    <Message v-if="cliente?.datosPorRevisar" severity="warn" data-testid="aviso-por-revisar">
      Los datos fiscales de este cliente están <strong>por revisar</strong>: los capturó la tienda
      en línea. Compáralos con su Constancia de Situación Fiscal y confírmalos.
    </Message>
    <ResumenErrores
      :errores="form.resumen.value"
      :general="form.general.value"
      :reintentar="form.reintentar.value"
      :etiquetas="etiquetas"
    />
    <Message v-if="aviso" severity="warn" data-testid="aviso-capital">{{ aviso }}</Message>

    <form class="formulario-cliente__form" @submit.prevent="guardar">
      <Tabs v-model:value="pestana">
        <TabList>
          <Tab value="identificacion">Identificación</Tab>
          <Tab value="fiscales" :disabled="fiscalBloqueado" data-testid="pestana-fiscales"
            >Datos fiscales</Tab
          >
          <Tab value="domicilio" :disabled="fiscalBloqueado" data-testid="pestana-domicilio"
            >Domicilio fiscal</Tab
          >
          <Tab value="contactos">Contactos</Tab>
        </TabList>
        <TabPanels>
          <TabPanel value="identificacion">
            <div class="formulario-cliente__campos">
              <label for="cliente-telefono">Teléfono *</label>
              <InputText
                id="cliente-telefono"
                v-model="datos.telefono"
                inputmode="tel"
                maxlength="20"
                placeholder="477 123 4567"
                :invalid="!!(errorTelefonoVivo || form.de('telefono'))"
                data-testid="telefono"
              />
              <small
                v-if="errorTelefonoVivo || form.de('telefono')"
                class="campo__error"
                data-testid="error-telefono"
                >{{ errorTelefonoVivo || form.de('telefono') }}</small
              >

              <label for="cliente-nombre">Nombre *</label>
              <InputText
                id="cliente-nombre"
                v-model="datos.nombre"
                maxlength="150"
                :invalid="!!form.de('nombre')"
                data-testid="nombre"
              />
              <small v-if="form.de('nombre')" class="campo__error">{{ form.de('nombre') }}</small>

              <div class="formulario-cliente__casilla">
                <Checkbox
                  v-model="datos.esGenerico"
                  input-id="cliente-generico"
                  binary
                  data-testid="generico"
                />
                <label for="cliente-generico">Cliente genérico (público en general)</label>
              </div>
              <small v-if="datos.esGenerico" class="texto-secundario"
                >Los datos fiscales y el domicilio se llenan solos con los del público en
                general.</small
              >

              <label for="cliente-tipoVenta">Tipo de venta *</label>
              <Select
                v-model="datos.tipoVentaId"
                input-id="cliente-tipoVenta"
                :options="tiposVentaActivos"
                option-label="nombre"
                option-value="id"
                :invalid="!!form.de('tipoVentaId')"
                data-testid="tipo-venta"
              />
              <small v-if="form.de('tipoVentaId')" class="campo__error">{{
                form.de('tipoVentaId')
              }}</small>

              <label for="cliente-estatus">Estatus</label>
              <Select
                v-model="datos.activo"
                input-id="cliente-estatus"
                :options="estatus"
                option-label="etiqueta"
                option-value="valor"
              />
            </div>
          </TabPanel>

          <TabPanel value="fiscales">
            <div class="formulario-cliente__campos">
              <label for="cliente-tipoPersona">Tipo de persona *</label>
              <Select
                v-model="datos.tipoPersona"
                input-id="cliente-tipoPersona"
                :options="tipos"
                option-label="etiqueta"
                option-value="valor"
                :invalid="!!form.de('tipoPersona')"
                data-testid="tipo-persona"
              />
              <small v-if="form.de('tipoPersona')" class="campo__error">{{
                form.de('tipoPersona')
              }}</small>

              <label for="cliente-rfc">RFC *</label>
              <InputText
                id="cliente-rfc"
                v-model="datos.rfc"
                maxlength="13"
                :invalid="!!(errorRfcVivo || form.de('rfc'))"
                data-testid="rfc"
              />
              <small
                v-if="errorRfcVivo || form.de('rfc')"
                class="campo__error"
                data-testid="error-rfc"
                >{{ errorRfcVivo || form.de('rfc') }}</small
              >

              <label for="cliente-razonSocial">Razón social * (sin régimen capital)</label>
              <InputText
                id="cliente-razonSocial"
                v-model="datos.razonSocial"
                maxlength="254"
                :invalid="!!form.de('razonSocial')"
              />
              <small v-if="form.de('razonSocial')" class="campo__error">{{
                form.de('razonSocial')
              }}</small>

              <template v-if="datos.tipoPersona === 'moral'">
                <label for="cliente-regimenCapital">Régimen capital</label>
                <Select
                  v-model="datos.regimenCapitalId"
                  input-id="cliente-regimenCapital"
                  :options="capitales"
                  option-label="abreviatura"
                  option-value="id"
                  show-clear
                />
              </template>

              <label for="cliente-regimenFiscal">Régimen fiscal *</label>
              <Select
                v-model="datos.regimenFiscal"
                input-id="cliente-regimenFiscal"
                :options="regimenes"
                option-value="clave"
                :option-label="(o: Opcion) => `${o.clave} — ${o.descripcion}`"
                :disabled="!datos.tipoPersona"
                :invalid="!!form.de('regimenFiscal')"
              />
              <small v-if="form.de('regimenFiscal')" class="campo__error">{{
                form.de('regimenFiscal')
              }}</small>

              <label for="cliente-usoCfdi">Uso CFDI *</label>
              <Select
                v-model="datos.usoCfdi"
                input-id="cliente-usoCfdi"
                :options="usos"
                option-value="clave"
                :option-label="(o: Opcion) => `${o.clave} — ${o.descripcion}`"
                :disabled="!datos.tipoPersona"
                :invalid="!!form.de('usoCfdi')"
              />
              <small v-if="form.de('usoCfdi')" class="campo__error">{{ form.de('usoCfdi') }}</small>
            </div>
          </TabPanel>

          <TabPanel value="domicilio">
            <div class="formulario-cliente__campos">
              <label for="cliente-calle">Calle *</label>
              <InputText
                id="cliente-calle"
                v-model="datos.calle"
                maxlength="100"
                :invalid="!!form.de('calle')"
              />
              <small v-if="form.de('calle')" class="campo__error">{{ form.de('calle') }}</small>

              <label for="cliente-noExterior">No. exterior *</label>
              <InputText
                id="cliente-noExterior"
                v-model="datos.noExterior"
                maxlength="20"
                :invalid="!!form.de('noExterior')"
              />
              <small v-if="form.de('noExterior')" class="campo__error">{{
                form.de('noExterior')
              }}</small>

              <label for="cliente-noInterior">No. interior</label>
              <InputText id="cliente-noInterior" v-model="datos.noInterior" maxlength="20" />

              <SelectorCodigoPostal v-model="domicilio" id-prefijo="cliente" />
              <small v-if="form.de('codigoPostal')" class="campo__error">{{
                form.de('codigoPostal')
              }}</small>
              <small v-if="form.de('colonia')" class="campo__error">{{ form.de('colonia') }}</small>
            </div>
          </TabPanel>

          <TabPanel value="contactos">
            <p v-if="!cliente?.contactos.length" class="texto-secundario">
              Sin contactos. El contacto principal se crea con el teléfono del cliente al guardar.
            </p>
            <ul v-else class="formulario-cliente__contactos" data-testid="contactos">
              <li v-for="c in cliente.contactos" :key="c.id">
                <strong>{{ c.esPrincipal ? '★ ' : '' }}{{ c.nombre }}</strong>
                <span v-if="c.telefono">{{ c.telefono }}</span>
                <span v-if="c.correo">{{ c.correo }}</span>
                <span v-if="c.recibeFacturas">🧾 Facturas</span>
                <Tag :value="c.estado" :severity="severidadContacto(c.estado)" />
              </li>
            </ul>
          </TabPanel>
        </TabPanels>
      </Tabs>

      <div class="formulario-cliente__botones">
        <Button
          v-if="cliente?.datosPorRevisar"
          type="button"
          label="Confirmar datos fiscales"
          icon="pi pi-check-circle"
          severity="success"
          :loading="guardando"
          data-testid="confirmar-fiscales"
          @click="confirmarFiscales"
        />
        <Button type="button" label="Cancelar" severity="secondary" text @click="visible = false" />
        <Button
          type="submit"
          label="Guardar cliente"
          :loading="guardando"
          data-testid="guardar-cliente"
        />
      </div>
    </form>
  </Dialog>
</template>

<style scoped>
.formulario-cliente__form {
  display: grid;
  gap: 1rem;
  min-width: min(40rem, 90vw);
}

.formulario-cliente__campos {
  display: grid;
  gap: 0.5rem;
}

.formulario-cliente__casilla {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  margin-top: 0.5rem;
}

.formulario-cliente__contactos {
  display: grid;
  gap: 0.5rem;
  padding: 0;
  list-style: none;
}

.formulario-cliente__contactos li {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.75rem;
}

.formulario-cliente__botones {
  display: flex;
  justify-content: flex-end;
  gap: 0.5rem;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}
</style>
