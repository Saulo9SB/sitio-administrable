<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable from 'primevue/datatable'
import Dialog from 'primevue/dialog'
import InputNumber from 'primevue/inputnumber'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'
import Tag from 'primevue/tag'
import Textarea from 'primevue/textarea'
import ToggleSwitch from 'primevue/toggleswitch'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import { cpsATexto, leerCps, type CpZona } from '@/components/zonas/cps'

/**
 * ADM-029: zonas de entrega a domicilio por sucursal (API-049): nombre, códigos postales (o
 * colonias), costo de envío y compra mínima. Lo que se captura aquí lo usa el checkout (PUB-026).
 */
interface Zona {
  id: string
  sucursalId: string
  nombre: string
  costo: number
  minimoCompra: number
  activa: boolean
  cps: CpZona[]
}
interface Sucursal {
  id: string
  nombre: string
  abreviatura: string
}

const lista = useErroresFormulario()
const form = useErroresFormulario()
const sucursales = ref<Sucursal[]>([])
const sucursalId = ref<string | null>(null)
const zonas = ref<Zona[]>([])
const cargando = ref(false)

async function cargarSucursales() {
  try {
    const empresas = await api<{ id: string }[]>('/empresas')
    const listas = await Promise.all(
      empresas.map((e) => api<Sucursal[]>(`/empresas/${e.id}/sucursales?activa=true`)),
    )
    sucursales.value = listas.flat()
    sucursalId.value ??= sucursales.value[0]?.id ?? null
  } catch (e) {
    lista.capturar(e)
  }
}

async function cargar() {
  if (!sucursalId.value) return
  cargando.value = true
  lista.limpiar()
  try {
    zonas.value = await api<Zona[]>(`/delivery-zones?sucursal=${sucursalId.value}`)
  } catch (e) {
    zonas.value = []
    lista.capturar(e)
  } finally {
    cargando.value = false
  }
}
watch(sucursalId, () => void cargar())
onMounted(cargarSucursales)

// ---- Formulario
const dialogo = ref(false)
const editando = ref<string | null>(null)
const guardando = ref(false)
const datos = reactive({ nombre: '', costo: 0, minimoCompra: 0, activa: true, cpsTexto: '' })
const lecturaCps = computed(() => leerCps(datos.cpsTexto))
const intento = ref(false)

function abrir(z?: Zona) {
  form.limpiar()
  intento.value = false
  editando.value = z?.id ?? null
  Object.assign(datos, {
    nombre: z?.nombre ?? '',
    costo: z?.costo ?? 0,
    minimoCompra: z?.minimoCompra ?? 0,
    activa: z?.activa ?? true,
    cpsTexto: z ? cpsATexto(z.cps) : '',
  })
  dialogo.value = true
}

const errorCps = computed(() =>
  intento.value && lecturaCps.value.errores.length
    ? lecturaCps.value.errores.join(' ')
    : form.de('cps'),
)

async function guardar() {
  intento.value = true
  if (lecturaCps.value.errores.length) return
  guardando.value = true
  form.limpiar()
  const cuerpo = {
    sucursalId: sucursalId.value,
    nombre: datos.nombre.trim(),
    costo: datos.costo,
    minimoCompra: datos.minimoCompra,
    activa: datos.activa,
    cps: lecturaCps.value.cps,
  }
  try {
    if (editando.value)
      await api(`/delivery-zones/${editando.value}`, { method: 'PUT', body: cuerpo })
    else await api('/delivery-zones', { method: 'POST', body: cuerpo })
    dialogo.value = false
    await cargar()
  } catch (e) {
    form.capturar(e)
  } finally {
    guardando.value = false
  }
}

const moneda = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })
const resumenCps = (cps: CpZona[]) => {
  const textos = cps.map((c) => (c.colonia ? `${c.cp} (${c.colonia})` : c.cp))
  return textos.length > 4
    ? `${textos.slice(0, 4).join(', ')} y ${textos.length - 4} más`
    : textos.join(', ')
}
</script>

<template>
  <section class="vista zonas">
    <header class="zonas__encabezado">
      <div>
        <h1>Zonas de entrega</h1>
        <p class="texto-secundario">
          Costo de envío y compra mínima por zona; cada zona cubre códigos postales o colonias.
        </p>
      </div>
      <Button
        label="Nueva zona"
        icon="pi pi-plus"
        :disabled="!sucursalId"
        data-testid="nueva-zona"
        @click="abrir()"
      />
    </header>

    <ResumenErrores
      :errores="[]"
      :general="lista.general.value"
      :reintentar="lista.reintentar.value ? cargar : undefined"
    />

    <label class="zonas__sucursal">
      <span>Sucursal</span>
      <Select
        v-model="sucursalId"
        :options="sucursales"
        option-label="nombre"
        option-value="id"
        placeholder="Elige una sucursal"
        aria-label="Sucursal"
        data-testid="sucursal"
      />
    </label>

    <EstadoVacio
      v-if="!cargando && sucursalId && zonas.length === 0 && !lista.general.value"
      titulo="Esta sucursal no tiene zonas de entrega"
      descripcion="Sin zonas, la tienda en línea solo ofrece recoger en mostrador."
    />
    <DataTable
      v-else-if="sucursalId"
      :value="zonas"
      data-key="id"
      :loading="cargando"
      data-testid="tabla-zonas"
    >
      <Column field="nombre" header="Zona" />
      <Column header="Códigos postales">
        <template #body="{ data }">{{ resumenCps(data.cps) }}</template>
      </Column>
      <Column header="Envío">
        <template #body="{ data }">{{
          data.costo === 0 ? 'Gratis' : moneda.format(data.costo)
        }}</template>
      </Column>
      <Column header="Compra mínima">
        <template #body="{ data }">{{
          data.minimoCompra === 0 ? '—' : moneda.format(data.minimoCompra)
        }}</template>
      </Column>
      <Column header="Estado">
        <template #body="{ data }">
          <Tag
            :value="data.activa ? 'Activa' : 'Inactiva'"
            :severity="data.activa ? 'success' : 'secondary'"
          />
        </template>
      </Column>
      <Column header="">
        <template #body="{ data }">
          <Button
            label="Editar"
            icon="pi pi-pencil"
            text
            :data-testid="`editar-${data.id}`"
            @click="abrir(data)"
          />
        </template>
      </Column>
    </DataTable>

    <Dialog
      v-model:visible="dialogo"
      modal
      :header="editando ? 'Editar zona' : 'Nueva zona'"
      :style="{ width: 'min(34rem, 95vw)' }"
    >
      <form class="zonas__form" novalidate data-testid="form-zona" @submit.prevent="guardar">
        <ResumenErrores :errores="form.resumen.value" :general="form.general.value" />
        <label class="zonas__campo">
          <span>Nombre</span>
          <InputText
            v-model="datos.nombre"
            :invalid="!!form.de('nombre')"
            data-testid="nombre-zona"
          />
          <small v-if="form.de('nombre')" class="zonas__error">{{ form.de('nombre') }}</small>
        </label>
        <div class="zonas__fila">
          <label class="zonas__campo">
            <span>Costo de envío</span>
            <InputNumber
              v-model="datos.costo"
              mode="currency"
              currency="MXN"
              locale="es-MX"
              :min="0"
            />
            <small v-if="form.de('costo')" class="zonas__error">{{ form.de('costo') }}</small>
          </label>
          <label class="zonas__campo">
            <span>Compra mínima</span>
            <InputNumber
              v-model="datos.minimoCompra"
              mode="currency"
              currency="MXN"
              locale="es-MX"
              :min="0"
            />
            <small v-if="form.de('minimoCompra')" class="zonas__error">{{
              form.de('minimoCompra')
            }}</small>
          </label>
        </div>
        <label class="zonas__campo">
          <span>Códigos postales</span>
          <Textarea
            v-model="datos.cpsTexto"
            rows="5"
            :invalid="!!errorCps"
            placeholder="Uno por renglón: 37000, o 37000 Centro para una sola colonia"
            data-testid="cps-zona"
          />
          <small v-if="errorCps" class="zonas__error" data-testid="error-cps">{{ errorCps }}</small>
          <small v-else class="texto-secundario"
            >{{ lecturaCps.cps.length }} códigos postales o colonias</small
          >
        </label>
        <label class="zonas__activa">
          <ToggleSwitch v-model="datos.activa" />
          <span>Zona activa</span>
        </label>
        <div class="zonas__acciones">
          <Button label="Cancelar" text type="button" @click="dialogo = false" />
          <Button label="Guardar" type="submit" :loading="guardando" data-testid="guardar-zona" />
        </div>
      </form>
    </Dialog>
  </section>
</template>

<style scoped>
.zonas__encabezado {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
}
.zonas__sucursal {
  display: grid;
  gap: 0.25rem;
  max-width: 20rem;
  margin-block: 1rem;
}
.zonas__form {
  display: grid;
  gap: 1rem;
}
.zonas__campo {
  display: grid;
  gap: 0.25rem;
}
.zonas__fila {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr));
  gap: 1rem;
}
.zonas__activa {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}
.zonas__error {
  color: var(--p-red-600, #dc2626);
}
.zonas__acciones {
  display: flex;
  justify-content: flex-end;
  gap: 0.5rem;
}
</style>
