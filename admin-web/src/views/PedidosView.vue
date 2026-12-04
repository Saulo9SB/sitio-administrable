<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable, { type DataTablePageEvent, type DataTableRowClickEvent } from 'primevue/datatable'
import Drawer from 'primevue/drawer'
import IconField from 'primevue/iconfield'
import InputIcon from 'primevue/inputicon'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'
import Tag from 'primevue/tag'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import EstadoBadge from '@/components/comunes/EstadoBadge.vue'
import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import ResumenDia from '@/components/pedidos/ResumenDia.vue'
import DetallePedido from '@/components/pedidos/DetallePedido.vue'
import { usePollingPedidos } from '@/components/pedidos/polling'
import { estadoDe } from '@/components/comunes/estados'
import {
  aParametros,
  aQuery,
  ESTADOS_ENTREGA,
  ESTADOS_PAGO,
  ETIQUETA_METODO,
  ETIQUETA_TIPO,
  hayFiltros,
  leerFiltros,
  METODOS,
  TIPOS_ENTREGA,
  type FiltrosPedidos,
} from '@/components/pedidos/filtros'

/**
 * ADM-030: lista de pedidos (API-050) con filtros de RF-O02 guardados en la URL y badges de estado
 * de pago y de entrega por separado, siempre con texto. La sucursal la limita el servidor (SEC-009).
 */
interface PedidoResumen {
  id: string
  folio: string
  sucursalId: string
  clienteNombre: string
  clienteTelefono: string
  tipoEntrega: string
  metodoPago: string
  estadoPago: string
  estadoEntrega: string
  requiereFactura: boolean
  total: number
  createdAt: string
  expiresAt: string | null
  paidAt: string | null
}
interface Pagina<T> {
  items: T[]
  total: number
  numeroPagina: number
  tamano: number
}

const route = useRoute()
const router = useRouter()
const lista = useErroresFormulario()
const pedidos = ref<PedidoResumen[]>([])
const total = ref(0)
const cargando = ref(false)

/** Los filtros salen siempre de la URL: ella es la única fuente de verdad. */
const filtros = computed(() => leerFiltros(route.query))
const q = ref(filtros.value.q)

function aplicar(cambio: Partial<FiltrosPedidos>, conservarPagina = false) {
  const siguiente = { ...filtros.value, ...cambio }
  if (!conservarPagina) siguiente.pagina = 1
  void router.replace({ query: aQuery(siguiente) })
}

async function cargar() {
  cargando.value = true
  lista.limpiar()
  try {
    const resp = await api<Pagina<PedidoResumen>>(`/orders?${aParametros(filtros.value)}`)
    pedidos.value = resp.items
    conocer(resp.items)
    total.value = resp.total
  } catch (e) {
    pedidos.value = []
    total.value = 0
    lista.capturar(e)
  } finally {
    cargando.value = false
  }
}

// Solo los filtros recargan la lista; abrir o cerrar el detalle (?pedido=) no.
watch(
  () => aParametros(filtros.value).toString(),
  () => void cargar(),
  { immediate: true },
)

// ADM-032: el pedido abierto también vive en la URL (?pedido=id) para poder compartirlo.
const pedidoAbierto = computed(() => {
  const v = route.query.pedido
  return typeof v === 'string' && /^[0-9a-f-]{36}$/i.test(v) ? v : null
})
const panel = computed({
  get: () => pedidoAbierto.value !== null,
  set: (abierto: boolean) => {
    if (!abierto) cerrarDetalle()
  },
})
function abrirDetalle(e: Pick<DataTableRowClickEvent, 'data'>) {
  const p = e.data as PedidoResumen
  void router.replace({ query: { ...route.query, pedido: p.id } })
}
function cerrarDetalle() {
  const resto = { ...route.query }
  delete resto.pedido
  void router.replace({ query: resto })
}
watch(
  () => filtros.value.q,
  (v) => {
    if (v !== q.value.trim()) q.value = v
  },
)

// La búsqueda espera a que se deje de escribir.
let espera: ReturnType<typeof setTimeout> | undefined
watch(q, (v) => {
  clearTimeout(espera)
  espera = setTimeout(() => {
    if (v.trim() !== filtros.value.q) aplicar({ q: v })
  }, 300)
})

// ADM-031: pedidos nuevos o recién pagados se resaltan unos segundos y recargan lista y resumen.
const resumenDia = ref<InstanceType<typeof ResumenDia>>()
const resaltados = ref(new Set<string>())
const avisoNuevos = ref(0)
const { sonido, alternarSonido, conocer } = usePollingPedidos((ids) => {
  resaltados.value = new Set([...resaltados.value, ...ids])
  avisoNuevos.value += ids.length
  void cargar()
  void resumenDia.value?.cargar()
  setTimeout(() => {
    const quedan = new Set(resaltados.value)
    ids.forEach((id) => quedan.delete(id))
    resaltados.value = quedan
  }, 15_000)
})
const claseFila = (p: PedidoResumen) =>
  resaltados.value.has(p.id) ? 'pedidos__fila pedidos__fila--nueva' : 'pedidos__fila'

function cambiarPagina(e: DataTablePageEvent) {
  // El paginador también emite al ajustar su posición mientras carga; solo cuenta lo que pide la persona.
  if (cargando.value) return
  aplicar({ pagina: e.page + 1, tamano: e.rows }, true)
}

function limpiar() {
  q.value = ''
  void router.replace({ query: {} })
}

const opciones = (claves: readonly string[], etiqueta: (c: string) => string) =>
  claves.map((c) => ({ valor: c, etiqueta: etiqueta(c) }))
const opcionesPago = opciones(ESTADOS_PAGO, (c) => estadoDe('pago', c).texto)
const opcionesEntrega = opciones(ESTADOS_ENTREGA, (c) => estadoDe('entrega', c).texto)
const opcionesTipo = opciones(TIPOS_ENTREGA, (c) => ETIQUETA_TIPO[c] ?? c)
const opcionesMetodo = opciones(METODOS, (c) => ETIQUETA_METODO[c] ?? c)

const moneda = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })
const fechaHora = new Intl.DateTimeFormat('es-MX', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Mexico_City',
})
const telefono = (t: string) =>
  t.length === 10 ? `${t.slice(0, 3)} ${t.slice(3, 6)} ${t.slice(6)}` : t
</script>

<template>
  <section class="vista pedidos">
    <header class="pedidos__encabezado">
      <div>
        <h1>Pedidos</h1>
        <p class="texto-secundario">
          Pedidos de la tienda en línea, del más reciente al más antiguo.
        </p>
      </div>
    </header>

    <div class="pedidos__vivo">
      <p v-if="avisoNuevos" class="pedidos__aviso" role="status" data-testid="aviso-nuevos">
        <i class="pi pi-bell" aria-hidden="true" />
        {{
          avisoNuevos === 1
            ? 'Hay 1 pedido nuevo o pagado'
            : `Hay ${avisoNuevos} pedidos nuevos o pagados`
        }}
        <button type="button" class="pedidos__descartar" @click="avisoNuevos = 0">Entendido</button>
      </p>
      <span v-else class="texto-secundario">Se actualiza cada 30 segundos.</span>
      <Button
        :label="sonido ? 'Sonido activado' : 'Sonido desactivado'"
        :icon="sonido ? 'pi pi-volume-up' : 'pi pi-volume-off'"
        text
        size="small"
        :aria-pressed="sonido"
        data-testid="alternar-sonido"
        @click="alternarSonido"
      />
    </div>

    <ResumenDia ref="resumenDia" />

    <ResumenErrores
      :errores="[]"
      :general="lista.general.value"
      :reintentar="lista.reintentar.value ? cargar : undefined"
    />

    <div class="pedidos__filtros" data-testid="filtros-pedidos">
      <IconField>
        <InputIcon class="pi pi-search" />
        <InputText
          v-model="q"
          placeholder="Folio, teléfono o nombre"
          aria-label="Buscar pedido"
          data-testid="buscar"
        />
      </IconField>
      <Select
        :model-value="filtros.estadoPago"
        :options="opcionesPago"
        option-label="etiqueta"
        option-value="valor"
        placeholder="Cualquier pago"
        show-clear
        aria-label="Filtrar por estado de pago"
        data-testid="filtro-pago"
        @update:model-value="(v: string | null) => aplicar({ estadoPago: v ?? null })"
      />
      <Select
        :model-value="filtros.estadoEntrega"
        :options="opcionesEntrega"
        option-label="etiqueta"
        option-value="valor"
        placeholder="Cualquier entrega"
        show-clear
        aria-label="Filtrar por estado de entrega"
        @update:model-value="(v: string | null) => aplicar({ estadoEntrega: v ?? null })"
      />
      <Select
        :model-value="filtros.tipoEntrega"
        :options="opcionesTipo"
        option-label="etiqueta"
        option-value="valor"
        placeholder="Recoger y domicilio"
        show-clear
        aria-label="Filtrar por tipo de entrega"
        @update:model-value="(v: string | null) => aplicar({ tipoEntrega: v ?? null })"
      />
      <Select
        :model-value="filtros.metodo"
        :options="opcionesMetodo"
        option-label="etiqueta"
        option-value="valor"
        placeholder="Todos los métodos"
        show-clear
        aria-label="Filtrar por método de pago"
        @update:model-value="(v: string | null) => aplicar({ metodo: v ?? null })"
      />
      <label class="pedidos__fecha">
        <span>Desde</span>
        <input
          type="date"
          :value="filtros.desde ?? ''"
          data-testid="desde"
          @change="aplicar({ desde: ($event.target as HTMLInputElement).value || null })"
        />
      </label>
      <label class="pedidos__fecha">
        <span>Hasta</span>
        <input
          type="date"
          :value="filtros.hasta ?? ''"
          @change="aplicar({ hasta: ($event.target as HTMLInputElement).value || null })"
        />
      </label>
      <Button
        v-if="hayFiltros(filtros)"
        label="Limpiar filtros"
        icon="pi pi-filter-slash"
        text
        data-testid="limpiar-filtros"
        @click="limpiar"
      />
    </div>

    <EstadoVacio
      v-if="!cargando && total === 0 && !lista.general.value"
      :titulo="hayFiltros(filtros) ? 'No hay pedidos con esos filtros' : 'Todavía no hay pedidos'"
      :descripcion="
        hayFiltros(filtros)
          ? 'Cambia o limpia los filtros para ver más pedidos.'
          : 'Los pedidos de la tienda en línea aparecerán aquí.'
      "
      data-testid="sin-pedidos"
    />
    <DataTable
      v-else
      :value="pedidos"
      data-key="id"
      lazy
      paginator
      :rows="filtros.tamano"
      :first="(filtros.pagina - 1) * filtros.tamano"
      :total-records="total"
      :rows-per-page-options="[25, 50, 100]"
      :loading="cargando"
      data-testid="tabla-pedidos"
      row-hover
      :row-class="claseFila"
      @page="cambiarPagina"
      @row-click="abrirDetalle"
    >
      <Column header="Folio">
        <template #body="{ data }">
          <button
            type="button"
            class="pedidos__folio"
            :aria-label="`Ver pedido ${data.folio}`"
            :data-testid="`ver-${data.id}`"
            @click.stop="abrirDetalle({ data })"
          >
            {{ data.folio }}
          </button>
          <div class="texto-secundario">{{ fechaHora.format(new Date(data.createdAt)) }}</div>
        </template>
      </Column>
      <Column header="Cliente">
        <template #body="{ data }">
          <div>{{ data.clienteNombre }}</div>
          <small class="texto-secundario">{{ telefono(data.clienteTelefono) }}</small>
          <Tag
            v-if="data.requiereFactura"
            value="Factura"
            severity="info"
            class="pedidos__factura"
          />
        </template>
      </Column>
      <Column header="Entrega">
        <template #body="{ data }">
          <div>{{ ETIQUETA_TIPO[data.tipoEntrega] ?? data.tipoEntrega }}</div>
          <small class="texto-secundario">{{
            ETIQUETA_METODO[data.metodoPago] ?? data.metodoPago
          }}</small>
        </template>
      </Column>
      <Column header="Pago">
        <template #body="{ data }">
          <EstadoBadge tipo="pago" :estado="data.estadoPago" />
        </template>
      </Column>
      <Column header="Estado de entrega">
        <template #body="{ data }">
          <EstadoBadge tipo="entrega" :estado="data.estadoEntrega" />
        </template>
      </Column>
      <Column header="Total" class="pedidos__total">
        <template #body="{ data }">{{ moneda.format(data.total) }}</template>
      </Column>
    </DataTable>

    <Drawer
      v-model:visible="panel"
      position="right"
      header="Detalle del pedido"
      class="pedidos__panel"
      data-testid="panel-pedido"
    >
      <DetallePedido v-if="pedidoAbierto" :id="pedidoAbierto" @cambiado="cargar" />
    </Drawer>
  </section>
</template>

<style scoped>
.pedidos__encabezado {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
}
.pedidos__filtros {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-end;
  gap: 0.75rem;
  margin-block: 1rem;
}
.pedidos__fecha {
  display: grid;
  gap: 0.25rem;
  font-size: 0.875rem;
}
.pedidos__fecha input {
  min-height: 2.5rem;
  padding: 0 0.5rem;
  border: 1px solid var(--p-inputtext-border-color, #cbd5e1);
  border-radius: 6px;
  font: inherit;
}
.pedidos__folio {
  padding: 0;
  border: 0;
  background: transparent;
  color: var(--p-primary-color, inherit);
  font: inherit;
  font-weight: 700;
  font-variant-numeric: tabular-nums;
  text-decoration: underline;
  cursor: pointer;
}
:deep(.pedidos__fila) {
  cursor: pointer;
}
:deep(.pedidos__fila--nueva) {
  background: var(--p-highlight-background, #fef3c7) !important;
  box-shadow: inset 4px 0 0 var(--p-primary-color, #f59e0b);
}
.pedidos__vivo {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 0.5rem;
  margin-top: 0.5rem;
}
.pedidos__aviso {
  display: inline-flex;
  align-items: center;
  gap: 0.5rem;
  margin: 0;
  padding: 0.375rem 0.75rem;
  border-radius: 6px;
  background: var(--p-highlight-background, #fef3c7);
  font-weight: 600;
}
.pedidos__descartar {
  border: 0;
  background: transparent;
  color: inherit;
  font: inherit;
  font-weight: 400;
  text-decoration: underline;
  cursor: pointer;
}
:global(.pedidos__panel.p-drawer) {
  width: min(36rem, 100vw);
}
.pedidos__factura {
  display: flex;
  width: fit-content;
  margin-top: 0.25rem;
}
:deep(.pedidos__total) {
  text-align: right;
  font-variant-numeric: tabular-nums;
}
</style>
