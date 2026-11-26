<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable, { type DataTablePageEvent } from 'primevue/datatable'
import IconField from 'primevue/iconfield'
import InputIcon from 'primevue/inputicon'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'
import Tag from 'primevue/tag'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import FormularioCliente, { type ClienteDetalle } from '@/components/clientes/FormularioCliente.vue'
import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'

/**
 * ADM-036: clientes (API-060/061). Lista paginada en el servidor con búsqueda (teléfono, nombre,
 * RFC), filtros y la marca "Por revisar" de los datos fiscales capturados por la tienda en línea.
 */
interface ClienteResumen {
  id: string
  telefono: string
  nombre: string
  esGenerico: boolean
  rfc: string | null
  razonSocial: string | null
  tipoVentaClave: string
  tipoVentaNombre: string
  activo: boolean
  datosPorRevisar: boolean
  updatedAt: string
}
interface Pagina<T> {
  items: T[]
  total: number
  numeroPagina: number
  tamano: number
}

const lista = useErroresFormulario()
const clientes = ref<ClienteResumen[]>([])
const total = ref(0)
const pagina = ref(1)
const tamano = ref(25)
const cargando = ref(false)
const tiposVenta = ref<{ clave: string; nombre: string }[]>([])

const q = ref('')
const generico = ref<boolean | null>(null)
const tipoVenta = ref<string | null>(null)
const estatus = ref<string | null>('activo')

const opcionesGenerico = [
  { etiqueta: 'Genéricos', valor: true },
  { etiqueta: 'Con factura', valor: false },
]
const opcionesEstatus = [
  { etiqueta: 'Activos', valor: 'activo' },
  { etiqueta: 'Inactivos', valor: 'inactivo' },
]

async function cargar() {
  cargando.value = true
  lista.limpiar()
  try {
    const params = new URLSearchParams({
      pagina: String(pagina.value),
      tamano: String(tamano.value),
    })
    if (q.value.trim()) params.set('q', q.value.trim())
    if (generico.value !== null) params.set('generico', String(generico.value))
    if (tipoVenta.value) params.set('tipoVenta', tipoVenta.value)
    if (estatus.value) params.set('estatus', estatus.value)
    const resp = await api<Pagina<ClienteResumen>>(`/customers?${params}`)
    clientes.value = resp.items
    total.value = resp.total
  } catch (e) {
    lista.capturar(e)
  } finally {
    cargando.value = false
  }
}

onMounted(async () => {
  try {
    tiposVenta.value = await api('/sale-types')
  } catch {
    // Sin tipos de venta el filtro queda vacío; la lista sigue funcionando.
  }
  await cargar()
})

// Filtros: vuelven a la primera página. La búsqueda espera a que se deje de escribir.
let espera: ReturnType<typeof setTimeout> | undefined
watch(q, () => {
  clearTimeout(espera)
  espera = setTimeout(() => {
    pagina.value = 1
    void cargar()
  }, 300)
})
watch([generico, tipoVenta, estatus], () => {
  pagina.value = 1
  void cargar()
})

function cambiarPagina(e: DataTablePageEvent) {
  pagina.value = e.page + 1
  tamano.value = e.rows
  void cargar()
}

// ---- Formulario: al editar se pide el detalle completo (la lista solo trae el resumen).
const dialogo = ref(false)
const seleccionado = ref<ClienteDetalle | null>(null)
const abriendo = ref<string>()

function nuevo() {
  seleccionado.value = null
  dialogo.value = true
}

async function editar(c: ClienteResumen) {
  abriendo.value = c.id
  lista.limpiar()
  try {
    seleccionado.value = await api<ClienteDetalle>(`/customers/${c.id}`)
    dialogo.value = true
  } catch (e) {
    lista.capturar(e)
  } finally {
    abriendo.value = undefined
  }
}

const telefono = (t: string) =>
  t.length === 10 ? `${t.slice(0, 3)} ${t.slice(3, 6)} ${t.slice(6)}` : t
</script>

<template>
  <section class="vista clientes">
    <header class="clientes__encabezado">
      <div>
        <h1>Clientes</h1>
        <p class="texto-secundario">
          Clientes del mostrador y de la tienda en línea, con sus datos para facturar.
        </p>
      </div>
      <Button label="Nuevo cliente" icon="pi pi-plus" data-testid="nuevo-cliente" @click="nuevo" />
    </header>

    <ResumenErrores
      :errores="[]"
      :general="lista.general.value"
      :reintentar="lista.reintentar.value ? cargar : undefined"
    />

    <div class="clientes__filtros">
      <IconField>
        <InputIcon class="pi pi-search" />
        <InputText
          v-model="q"
          placeholder="Teléfono, nombre o RFC"
          aria-label="Buscar cliente"
          data-testid="buscar"
        />
      </IconField>
      <Select
        v-model="generico"
        :options="opcionesGenerico"
        option-label="etiqueta"
        option-value="valor"
        placeholder="Genéricos y con factura"
        show-clear
        aria-label="Filtrar por tipo de cliente"
      />
      <Select
        v-model="tipoVenta"
        :options="tiposVenta"
        option-label="nombre"
        option-value="clave"
        placeholder="Todos los tipos de venta"
        show-clear
        aria-label="Filtrar por tipo de venta"
      />
      <Select
        v-model="estatus"
        :options="opcionesEstatus"
        option-label="etiqueta"
        option-value="valor"
        placeholder="Activos e inactivos"
        show-clear
        aria-label="Filtrar por estatus"
      />
    </div>

    <EstadoVacio
      v-if="!cargando && total === 0 && !lista.general.value"
      titulo="No hay clientes con esos filtros"
      descripcion="Cambia la búsqueda o da de alta un cliente nuevo."
    />
    <DataTable
      v-else
      :value="clientes"
      data-key="id"
      lazy
      paginator
      :rows="tamano"
      :first="(pagina - 1) * tamano"
      :total-records="total"
      :rows-per-page-options="[25, 50, 100]"
      :loading="cargando"
      data-testid="tabla-clientes"
      @page="cambiarPagina"
    >
      <Column header="Teléfono">
        <template #body="{ data }">{{ telefono(data.telefono) }}</template>
      </Column>
      <Column header="Cliente">
        <template #body="{ data }">
          <div>{{ data.nombre }}</div>
          <small v-if="data.razonSocial" class="texto-secundario">{{ data.razonSocial }}</small>
        </template>
      </Column>
      <Column header="RFC">
        <template #body="{ data }">
          <Tag v-if="data.esGenerico" value="Genérico" severity="info" />
          <span v-else>{{ data.rfc }}</span>
        </template>
      </Column>
      <Column field="tipoVentaNombre" header="Tipo de venta" />
      <Column header="Estado">
        <template #body="{ data }">
          <div class="clientes__etiquetas">
            <Tag
              :value="data.activo ? 'Activo' : 'Inactivo'"
              :severity="data.activo ? 'success' : 'secondary'"
            />
            <Tag
              v-if="data.datosPorRevisar"
              value="Por revisar"
              severity="warn"
              data-testid="por-revisar"
            />
          </div>
        </template>
      </Column>
      <Column header="" style="width: 4rem">
        <template #body="{ data }">
          <Button
            icon="pi pi-pencil"
            text
            rounded
            :aria-label="`Editar ${data.nombre}`"
            :loading="abriendo === data.id"
            :data-testid="`editar-${data.id}`"
            @click="editar(data)"
          />
        </template>
      </Column>
    </DataTable>

    <FormularioCliente v-model:visible="dialogo" :cliente="seleccionado" @guardado="cargar" />
  </section>
</template>

<style scoped>
.clientes__encabezado {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
  flex-wrap: wrap;
}

.clientes__filtros {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  margin: 1rem 0;
}

.clientes__etiquetas {
  display: flex;
  flex-wrap: wrap;
  gap: 0.25rem;
}
</style>
