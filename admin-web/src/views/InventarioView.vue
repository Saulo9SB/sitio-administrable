<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable from 'primevue/datatable'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'
import Tag from 'primevue/tag'

import { api } from '@/api/http'
import { Permisos } from '@/auth/permissions'
import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import MovimientoInventario from '@/components/inventario/MovimientoInventario.vue'
import {
  almacenesDe,
  numero,
  type AlmacenOpcion,
  type Existencia,
  type SucursalConAlmacenes,
  type TipoMovimiento,
  type UnidadMedida,
} from '@/components/inventario/inventario'
import { useSessionStore } from '@/stores/session'

/**
 * ADM-026: existencias por producto y almacén (API-041) con físico, apartado y disponible;
 * entrada de mercancía (API-042) y ajuste con motivo (API-043). Un usuario de sucursal solo ve
 * sus almacenes (SEC-009, lo filtra la API). Registrar movimientos pide `inventario.ajustar`.
 */
const session = useSessionStore()
const puedeAjustar = computed(() => session.puede(Permisos.inventarioAjustar))

const existencias = ref<Existencia[]>([])
const almacenes = ref<AlmacenOpcion[]>([])
const unidades = ref<UnidadMedida[]>([])
const cargando = ref(false)
const error = ref('')
const aviso = ref('')
const busqueda = ref('')
const almacenFiltro = ref<string | null>(null)

const dialogo = ref(false)
const tipo = ref<TipoMovimiento>('entrada')
const desde = ref<Existencia>()

const visibles = computed(() => {
  const q = busqueda.value.trim().toLowerCase()
  return existencias.value.filter(
    (e) =>
      (!almacenFiltro.value || e.almacenId === almacenFiltro.value) &&
      (!q || e.productoNombre.toLowerCase().includes(q) || e.sku.toLowerCase().includes(q)),
  )
})

async function cargarExistencias() {
  cargando.value = true
  error.value = ''
  try {
    existencias.value = await api<Existencia[]>('/inventory')
  } catch {
    error.value = 'No se pudieron cargar las existencias. Intenta de nuevo.'
  } finally {
    cargando.value = false
  }
}

async function cargarAlmacenes() {
  const empresas = await api<{ id: string }[]>('/empresas')
  const sucursales = (
    await Promise.all(
      empresas.map((e) => api<SucursalConAlmacenes[]>(`/empresas/${e.id}/sucursales`)),
    )
  ).flat()
  almacenes.value = almacenesDe(sucursales)
}

onMounted(async () => {
  await Promise.all([
    cargarExistencias(),
    cargarAlmacenes().catch(() => (almacenes.value = [])),
    api<UnidadMedida[]>('/unidades-medida')
      .then((u) => (unidades.value = u))
      .catch(() => (unidades.value = [])),
  ])
})

function abrir(t: TipoMovimiento, e?: Existencia) {
  tipo.value = t
  desde.value = e
  aviso.value = ''
  dialogo.value = true
}

function guardado(e: Existencia) {
  const i = existencias.value.findIndex(
    (x) => x.productoId === e.productoId && x.almacenId === e.almacenId,
  )
  if (i >= 0) existencias.value[i] = e
  else existencias.value = [...existencias.value, e]
  aviso.value =
    tipo.value === 'entrada'
      ? `Entrada registrada: ${e.productoNombre} en ${e.almacenCodigo} ahora tiene ${numero(e.stock)}.`
      : `Ajuste aplicado: ${e.productoNombre} en ${e.almacenCodigo} ahora tiene ${numero(e.stock)}.`
}
</script>

<template>
  <section class="vista inventario">
    <header class="inventario__encabezado">
      <div>
        <h1>Inventario</h1>
        <p class="texto-secundario">
          Existencias por almacén. Disponible = físico − apartado para pedidos.
        </p>
      </div>
      <Button
        v-if="puedeAjustar"
        label="Registrar entrada"
        icon="pi pi-plus"
        data-testid="nueva-entrada"
        @click="abrir('entrada')"
      />
    </header>

    <Message v-if="aviso" severity="success" data-testid="aviso-inventario">{{ aviso }}</Message>
    <Message v-if="error" severity="error" data-testid="error-inventario">
      {{ error }}
      <Button label="Reintentar" size="small" text @click="cargarExistencias" />
    </Message>

    <div class="inventario__filtros">
      <label for="inv-buscar" class="sr-only">Buscar producto</label>
      <InputText
        id="inv-buscar"
        v-model="busqueda"
        placeholder="Buscar por nombre o SKU"
        data-testid="buscar"
      />
      <label for="inv-almacen" class="sr-only">Almacén</label>
      <Select
        v-model="almacenFiltro"
        input-id="inv-almacen"
        :options="almacenes"
        option-label="etiqueta"
        option-value="id"
        placeholder="Todos los almacenes"
        show-clear
        data-testid="filtro-almacen"
      />
    </div>

    <EstadoVacio
      v-if="!cargando && !error && existencias.length === 0"
      titulo="Aún no hay existencias"
      descripcion="Registra la primera entrada de mercancía para empezar a llevar el inventario."
      data-testid="sin-existencias"
    />
    <DataTable
      v-else
      :value="visibles"
      :loading="cargando"
      :data-key="(e: Existencia) => `${e.productoId}:${e.almacenId}`"
      size="small"
      data-testid="tabla-existencias"
    >
      <template #empty>Ningún producto coincide con la búsqueda.</template>
      <Column header="Producto">
        <template #body="{ data }">
          {{ data.productoNombre }} <span class="texto-secundario">{{ data.sku }}</span>
        </template>
      </Column>
      <Column header="Almacén">
        <template #body="{ data }">{{ data.almacenCodigo }} {{ data.almacenNombre }}</template>
      </Column>
      <Column header="Físico">
        <template #body="{ data }">{{ numero(data.stock) }}</template>
      </Column>
      <Column header="Apartado">
        <template #body="{ data }">{{ numero(data.reservado) }}</template>
      </Column>
      <Column header="Disponible">
        <template #body="{ data }">
          <strong>{{ numero(data.disponible) }}</strong>
          <Tag
            v-if="data.bajoMinimo"
            value="Bajo mínimo"
            severity="warn"
            class="inventario__tag"
            :data-testid="`bajo-minimo-${data.sku}`"
          />
        </template>
      </Column>
      <Column v-if="puedeAjustar" header="Acciones">
        <template #body="{ data }">
          <Button
            label="Entrada"
            size="small"
            text
            :data-testid="`entrada-${data.sku}-${data.almacenCodigo}`"
            @click="abrir('entrada', data)"
          />
          <Button
            label="Ajuste"
            size="small"
            text
            :data-testid="`ajuste-${data.sku}-${data.almacenCodigo}`"
            @click="abrir('ajuste', data)"
          />
        </template>
      </Column>
    </DataTable>

    <MovimientoInventario
      v-model:visible="dialogo"
      :tipo="tipo"
      :existencia="desde"
      :existencias="existencias"
      :almacenes="almacenes"
      :unidades="unidades"
      @guardado="guardado"
    />
  </section>
</template>

<style scoped>
.inventario__encabezado {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
  flex-wrap: wrap;
}
.inventario__filtros {
  display: flex;
  gap: 0.5rem;
  flex-wrap: wrap;
  margin-block: 1rem;
}
.inventario__tag {
  margin-inline-start: 0.5rem;
}
.sr-only {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip: rect(0 0 0 0);
  white-space: nowrap;
}
</style>
