<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable, { type DataTablePageEvent } from 'primevue/datatable'
import IconField from 'primevue/iconfield'
import InputIcon from 'primevue/inputicon'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'
import Tag from 'primevue/tag'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import EstadoBadge from '@/components/comunes/EstadoBadge.vue'
import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import { estadoDe } from '@/components/comunes/estados'
import AltaRapidaProducto from '@/components/productos/AltaRapidaProducto.vue'
import { FALTANTES } from '@/components/productos/tipos'
import {
  aParametros,
  aQuery,
  CAMPOS_FALTANTES,
  esCodigoBarras,
  ESTADOS_PRODUCTO,
  hayFiltros,
  leerFiltros,
  productoDelCodigo,
  type FiltrosProductos,
  type ProductoResumen,
} from '@/components/productos/lista'

/**
 * Productos. ADM-021: lista (API-037) con búsqueda, filtros en la URL ("le falta…", agotados, pocas
 * existencias, estado, categoría y marca) y lector de código de barras: el campo de búsqueda tiene
 * el foco; al escanear (código + Enter) abre el producto y, si no existe, ofrece el alta rápida.
 * ADM-022: alta rápida (nombre + imagen) que abre el formulario completo del borrador.
 */
interface Pagina<T> {
  items: T[]
  total: number
  numeroPagina: number
  tamano: number
}
interface Opcion {
  id: string
  nombre: string
  activa: boolean
}

const route = useRoute()
const router = useRouter()
const lista = useErroresFormulario()

const productos = ref<ProductoResumen[]>([])
const total = ref(0)
const cargando = ref(false)
const categorias = ref<Opcion[]>([])
const marcas = ref<Opcion[]>([])
const alta = ref(false)

/** Los filtros salen siempre de la URL: ella es la única fuente de verdad. */
const filtros = computed(() => leerFiltros(route.query))
const q = ref(filtros.value.q)

function aplicar(cambio: Partial<FiltrosProductos>, conservarPagina = false) {
  const siguiente = { ...filtros.value, ...cambio }
  if (!conservarPagina) siguiente.pagina = 1
  void router.replace({ query: aQuery(siguiente) })
}

async function cargar() {
  cargando.value = true
  lista.limpiar()
  try {
    const resp = await api<Pagina<ProductoResumen>>(`/products?${aParametros(filtros.value)}`)
    productos.value = resp.items
    total.value = resp.total
  } catch (e) {
    productos.value = []
    total.value = 0
    lista.capturar(e)
  } finally {
    cargando.value = false
  }
}

watch(
  () => aParametros(filtros.value).toString(),
  () => void cargar(),
  { immediate: true },
)

onMounted(async () => {
  try {
    const [cats, brands] = await Promise.all([
      api<Opcion[]>('/categories'),
      api<Opcion[]>('/marcas'),
    ])
    categorias.value = cats
    marcas.value = brands
  } catch {
    // Sin catálogos los filtros de categoría y marca quedan vacíos; la lista funciona igual.
  }
})

watch(
  () => filtros.value.q,
  (v) => {
    if (v !== q.value.trim()) q.value = v
  },
)

// La búsqueda espera a que se deje de escribir. Un código escaneado se resuelve con Enter.
let espera: ReturnType<typeof setTimeout> | undefined
watch(q, (v) => {
  clearTimeout(espera)
  if (esCodigoBarras(v)) return
  espera = setTimeout(() => {
    if (v.trim() !== filtros.value.q) aplicar({ q: v })
  }, 300)
})

// ---- Lector de código de barras: escribe el código y manda Enter.
const codigoSinProducto = ref('')

async function alEnter() {
  const texto = q.value.trim()
  codigoSinProducto.value = ''
  if (!esCodigoBarras(texto)) {
    clearTimeout(espera)
    aplicar({ q: texto })
    return
  }
  try {
    const resp = await api<Pagina<ProductoResumen>>(
      `/products?q=${encodeURIComponent(texto)}&pagina=1&tamano=25`,
    )
    const producto = productoDelCodigo(texto, resp.items)
    if (producto) {
      await router.push({ name: 'producto', params: { id: producto.id } })
      return
    }
    codigoSinProducto.value = texto
    q.value = ''
  } catch (e) {
    lista.capturar(e)
  }
}

function darDeAlta() {
  alta.value = true
}

function cambiarPagina(e: DataTablePageEvent) {
  // El paginador también emite al ajustar su posición mientras carga; solo cuenta lo que pide la persona.
  if (cargando.value) return
  aplicar({ pagina: e.page + 1, tamano: e.rows }, true)
}

function limpiar() {
  q.value = ''
  codigoSinProducto.value = ''
  void router.replace({ query: {} })
}

const moneda = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })
const numero = new Intl.NumberFormat('es-MX', { maximumFractionDigits: 3 })

const opcionesEstado = ESTADOS_PRODUCTO.map((e) => ({
  valor: e,
  etiqueta: estadoDe('producto', e).texto,
}))
const opcionesFalta = CAMPOS_FALTANTES.map((c) => ({
  valor: c,
  etiqueta: FALTANTES[c]?.etiqueta ?? c,
}))
const opcionesExistencias = [
  { valor: 'agotado', etiqueta: 'Agotados' },
  { valor: 'pocas', etiqueta: 'Pocas existencias' },
]

const faltantesTexto = (p: ProductoResumen) =>
  p.faltantes.map((f) => FALTANTES[f]?.etiqueta ?? f).join(', ')
const filtrando = computed(() => hayFiltros(filtros.value))
</script>

<template>
  <section class="vista productos">
    <header class="productos__encabezado">
      <div>
        <h1>Productos</h1>
        <p class="texto-secundario">Catálogo de la tienda.</p>
      </div>
      <Button
        label="Nuevo producto"
        icon="pi pi-plus"
        data-testid="nuevo-producto"
        @click="alta = true"
      />
    </header>

    <ResumenErrores
      :errores="[]"
      :general="lista.general.value"
      :reintentar="lista.reintentar.value ? cargar : undefined"
    />

    <div class="productos__filtros">
      <IconField class="productos__buscar">
        <InputIcon class="pi pi-search" />
        <InputText
          v-model="q"
          autofocus
          placeholder="Buscar o escanear código"
          aria-label="Buscar por nombre, SKU o código de barras; también puedes escanear"
          data-testid="buscar"
          @keydown.enter.prevent="alEnter"
        />
      </IconField>
      <Select
        :model-value="filtros.estado"
        :options="opcionesEstado"
        option-label="etiqueta"
        option-value="valor"
        placeholder="Estado"
        show-clear
        aria-label="Filtrar por estado"
        data-testid="filtro-estado"
        @update:model-value="aplicar({ estado: $event ?? null })"
      />
      <Select
        :model-value="filtros.categoria"
        :options="categorias"
        option-label="nombre"
        option-value="id"
        placeholder="Categoría"
        show-clear
        filter
        aria-label="Filtrar por categoría"
        @update:model-value="aplicar({ categoria: $event ?? null })"
      />
      <Select
        :model-value="filtros.marca"
        :options="marcas"
        option-label="nombre"
        option-value="id"
        placeholder="Marca"
        show-clear
        filter
        aria-label="Filtrar por marca"
        @update:model-value="aplicar({ marca: $event ?? null })"
      />
      <Select
        :model-value="filtros.falta"
        :options="opcionesFalta"
        option-label="etiqueta"
        option-value="valor"
        placeholder="Le falta…"
        show-clear
        aria-label="Productos a los que les falta un dato para publicarse"
        data-testid="filtro-falta"
        @update:model-value="aplicar({ falta: $event ?? null })"
      />
      <Select
        :model-value="filtros.existencias"
        :options="opcionesExistencias"
        option-label="etiqueta"
        option-value="valor"
        placeholder="Existencias"
        show-clear
        aria-label="Filtrar por existencias"
        data-testid="filtro-existencias"
        @update:model-value="aplicar({ existencias: $event ?? null })"
      />
      <Button
        v-if="filtrando"
        label="Limpiar filtros"
        text
        size="small"
        data-testid="limpiar"
        @click="limpiar"
      />
    </div>

    <Message v-if="codigoSinProducto" severity="warn" data-testid="codigo-sin-producto">
      <span>No hay ningún producto con el código {{ codigoSinProducto }}.</span>
      <Button
        label="Dar de alta"
        size="small"
        text
        data-testid="alta-desde-codigo"
        @click="darDeAlta"
      />
      <small class="productos__nota"
        >Al crearlo, captura este código en el campo "Código de barras" del producto.</small
      >
    </Message>

    <EstadoVacio
      v-if="!cargando && productos.length === 0"
      :titulo="filtrando ? 'Ningún producto coincide' : 'Aún no hay productos'"
      :descripcion="
        filtrando
          ? 'Prueba con otra búsqueda o limpia los filtros.'
          : 'Da de alta tu primer producto con el botón Nuevo producto.'
      "
      data-testid="sin-productos"
    />
    <DataTable
      v-else
      :value="productos"
      data-key="id"
      lazy
      paginator
      :rows="filtros.tamano"
      :first="(filtros.pagina - 1) * filtros.tamano"
      :total-records="total"
      :rows-per-page-options="[25, 50, 100]"
      :loading="cargando"
      data-testid="tabla-productos"
      row-hover
      @page="cambiarPagina"
    >
      <Column field="sku" header="SKU" />
      <Column header="Nombre">
        <template #body="{ data }">
          <RouterLink :to="{ name: 'producto', params: { id: data.id } }">{{
            data.nombre
          }}</RouterLink>
          <small v-if="data.codigoBarras" class="productos__codigo">{{ data.codigoBarras }}</small>
        </template>
      </Column>
      <Column header="Categoría">
        <template #body="{ data }">{{ data.categoriaPrincipal ?? '—' }}</template>
      </Column>
      <Column header="Precio">
        <template #body="{ data }">{{
          data.precio === null ? '—' : moneda.format(data.precio)
        }}</template>
      </Column>
      <Column header="Disponible">
        <template #body="{ data }">
          <EstadoBadge v-if="data.disponible <= 0" tipo="producto" estado="agotado" />
          <span v-else>{{ numero.format(data.disponible) }}</span>
        </template>
      </Column>
      <Column header="Estado">
        <template #body="{ data }">
          <EstadoBadge tipo="producto" :estado="data.estado" />
        </template>
      </Column>
      <Column header="Le falta">
        <template #body="{ data }">
          <Tag
            v-if="data.faltantes.length"
            :value="`${data.faltantes.length}`"
            severity="warn"
            :title="faltantesTexto(data)"
            :aria-label="`Le falta: ${faltantesTexto(data)}`"
          />
        </template>
      </Column>
    </DataTable>

    <AltaRapidaProducto v-model:visible="alta" />
  </section>
</template>

<style scoped>
.productos__encabezado {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
  flex-wrap: wrap;
}

.productos__filtros {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem;
  margin: 1rem 0;
}

.productos__buscar {
  flex: 1 1 18rem;
  max-width: 24rem;
}

.productos__codigo {
  display: block;
  color: var(--p-text-muted-color, #5a564e);
}

.productos__nota {
  display: block;
}
</style>
