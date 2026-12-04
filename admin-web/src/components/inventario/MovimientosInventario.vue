<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable, { type DataTablePageEvent } from 'primevue/datatable'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'

import { api } from '@/api/http'
import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import {
  errorFechas,
  etiquetaTipo,
  numero,
  parametrosMovimientos,
  TIPOS_MOVIMIENTO,
  type FiltrosMovimientos,
  type PaginaMovimientos,
} from './inventario'

/**
 * ADM-027: historial de movimientos de inventario (API-044), más reciente primero, paginado en
 * el servidor y filtrado por fechas y tipo. Sin movimientos explica por qué puede estar vacío.
 */
const filtros = ref<FiltrosMovimientos>({
  desde: null,
  hasta: null,
  tipo: null,
  pagina: 1,
  tamano: 25,
})
const pagina = ref<PaginaMovimientos>({ items: [], total: 0, numeroPagina: 1, tamano: 25 })
const cargando = ref(false)
const error = ref('')
const hayFiltros = computed(
  () => !!(filtros.value.desde || filtros.value.hasta || filtros.value.tipo),
)
const fechaHora = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeStyle: 'short' })

async function cargar() {
  error.value = errorFechas(filtros.value) ?? ''
  if (error.value) return
  cargando.value = true
  try {
    pagina.value = await api<PaginaMovimientos>(
      `/inventory/movements?${parametrosMovimientos(filtros.value)}`,
    )
  } catch {
    error.value = 'No se pudo cargar el historial. Intenta de nuevo.'
  } finally {
    cargando.value = false
  }
}
onMounted(cargar)

function filtrar() {
  filtros.value.pagina = 1
  return cargar()
}

function limpiar() {
  filtros.value = { ...filtros.value, desde: null, hasta: null, tipo: null, pagina: 1 }
  return cargar()
}

function cambiarPagina(e: DataTablePageEvent) {
  filtros.value.pagina = e.page + 1
  filtros.value.tamano = e.rows
  return cargar()
}

defineExpose({ cargar })
</script>

<template>
  <section class="movimientos" aria-label="Historial de movimientos">
    <form class="movimientos__filtros" @submit.prevent="filtrar">
      <label for="mov-desde">Desde</label>
      <InputText id="mov-desde" v-model="filtros.desde" type="date" data-testid="desde" />
      <label for="mov-hasta">Hasta</label>
      <InputText id="mov-hasta" v-model="filtros.hasta" type="date" data-testid="hasta" />
      <label for="mov-tipo">Tipo</label>
      <Select
        v-model="filtros.tipo"
        input-id="mov-tipo"
        :options="[...TIPOS_MOVIMIENTO]"
        option-label="etiqueta"
        option-value="valor"
        placeholder="Todos"
        show-clear
        data-testid="tipo"
      />
      <Button type="submit" label="Filtrar" data-testid="filtrar" />
      <Button
        v-if="hayFiltros"
        label="Limpiar"
        text
        severity="secondary"
        data-testid="limpiar"
        @click="limpiar"
      />
    </form>

    <Message v-if="error" severity="error" data-testid="error-movimientos">{{ error }}</Message>

    <EstadoVacio
      v-if="!cargando && !error && pagina.total === 0"
      titulo="Sin movimientos"
      :descripcion="
        hayFiltros
          ? 'No hay movimientos con estos filtros. Prueba con otras fechas o con todos los tipos.'
          : 'Aquí aparecerán las entradas, los ajustes y los apartados de pedidos en cuanto ocurra el primero.'
      "
      data-testid="sin-movimientos"
    />
    <DataTable
      v-else
      :value="pagina.items"
      :loading="cargando"
      lazy
      paginator
      :rows="filtros.tamano"
      :first="(filtros.pagina - 1) * filtros.tamano"
      :total-records="pagina.total"
      :rows-per-page-options="[25, 50, 100]"
      data-key="id"
      size="small"
      data-testid="tabla-movimientos"
      @page="cambiarPagina"
    >
      <Column header="Fecha">
        <template #body="{ data }">{{ fechaHora.format(new Date(data.ocurridoAt)) }}</template>
      </Column>
      <Column header="Tipo">
        <template #body="{ data }">{{ etiquetaTipo(data.tipo) }}</template>
      </Column>
      <Column header="Producto" field="productoNombre" />
      <Column header="Almacén">
        <template #body="{ data }">{{ data.sucursalNombre }} · {{ data.almacenCodigo }}</template>
      </Column>
      <Column header="Cantidad">
        <template #body="{ data }">
          <span :class="{ negativo: data.cantidad < 0 }">
            {{ data.cantidad > 0 ? '+' : '' }}{{ numero(data.cantidad) }}
          </span>
        </template>
      </Column>
      <Column header="Motivo o referencia">
        <template #body="{ data }">{{ data.motivo ?? '—' }}</template>
      </Column>
      <Column header="Usuario" field="usuario" />
    </DataTable>
  </section>
</template>

<style scoped>
.movimientos__filtros {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  flex-wrap: wrap;
  margin-block: 1rem;
}
.negativo {
  color: var(--p-red-700, #a1261d);
}
</style>
