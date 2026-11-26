<script setup lang="ts">
import { conservarCompatibles, type LineaValidada } from '../../utils/carrito'
import {
  filtrosDesdeRuta,
  hayFiltros,
  rutaDesdeFiltros,
  type FiltrosCatalogo,
  type PaginaProductos,
  type ProductoResumen,
} from '../../utils/catalogo'

/**
 * PUB-018: catálogo. Los filtros viven en la URL (compartible) y la primera página se pinta en el
 * servidor (SEO); "Cargar más" agrega las siguientes en el navegador. Antes del catálogo se elige
 * la sucursal (PUB-016) si hay más de una.
 */
const route = useRoute()
const { imagesOrigin } = useRuntimeConfig().public
const { sucursales, actual, pedir, lista, cargar, elegir } = useSucursal()
const { data: tienda } = useTienda()

const filtros = computed(() => filtrosDesdeRuta(route.query))
const consulta = computed(() => ({ ...rutaDesdeFiltros(filtros.value), sucursal: actual.value?.id }))

const { data, error, refresh } = await useFetch<PaginaProductos>('/api/products', { query: consulta })
const { data: categorias } = useFetch<{ slug: string; nombre: string }[]>('/api/categories', {
  default: () => [],
})
const { data: marcas } = useFetch<{ slug: string; nombre: string }[]>('/api/brands', { default: () => [] })

const extra = ref<ProductoResumen[]>([])
const pagina = ref(1)
const cargando = ref(false)
watch(consulta, () => {
  extra.value = []
  pagina.value = 1
})

const productos = computed(() => [...(data.value?.productos ?? []), ...extra.value])
const total = computed(() => data.value?.total ?? 0)
const hayMas = computed(() => productos.value.length < total.value)

async function cargarMas() {
  cargando.value = true
  try {
    const r = await $fetch<PaginaProductos>('/api/products', {
      query: { ...consulta.value, pagina: pagina.value + 1 },
    })
    extra.value = [...extra.value, ...r.productos]
    pagina.value = r.pagina
  } finally {
    cargando.value = false
  }
}

const aplicar = (f: FiltrosCatalogo) => navigateTo({ path: '/productos', query: rutaDesdeFiltros(f) })
const limpiar = () => navigateTo('/productos')

// PUB-019: "Agregar" pone la cantidad mínima de la unidad; la ficha (PUB-020) permite elegir otra.
const carrito = useCarrito()

// PUB-024: cambiar de sucursal con productos en el carrito pide confirmación explícita.
const pendiente = ref<string | null>(null)
const revisandoCambio = ref(false)
const quitadas = ref<string[]>([])
const nombrePendiente = computed(() => sucursales.value.find((s) => s.id === pendiente.value)?.nombre ?? '')

function alElegir(id: string) {
  const c = carrito.carrito.value
  if (c.lineas.length > 0 && c.sucursalId && c.sucursalId !== id) {
    pendiente.value = id
    return
  }
  elegir(id)
}

async function conservar() {
  const id = pendiente.value
  if (!id) return
  revisandoCambio.value = true
  try {
    const c = carrito.carrito.value
    const r = await $fetch<{ lineas: LineaValidada[] }>('/api/cart/validate', {
      method: 'POST',
      body: { sucursal: id, lineas: c.lineas.map((l) => ({ slug: l.slug, cantidad: l.cantidad, precio: l.precio })) },
    })
    const resultado = conservarCompatibles(c, id, r.lineas)
    carrito.reemplazar(resultado.carrito)
    quitadas.value = resultado.quitadas
    elegir(id)
    pendiente.value = null
  } catch {
    quitadas.value = []
    agregado.value = 'No pudimos revisar tu carrito. Intenta de nuevo o elige vaciarlo.'
  } finally {
    revisandoCambio.value = false
  }
}

function vaciarYCambiar() {
  const id = pendiente.value
  if (!id) return
  carrito.reemplazar({ sucursalId: id, lineas: [] })
  quitadas.value = []
  elegir(id)
  pendiente.value = null
}

function cancelarCambio() {
  pendiente.value = null
  // La sucursal no cambia: se vuelve al catálogo de la actual.
  if (actual.value) pedir.value = false
}
const agregado = ref('')
function agregar(p: ProductoResumen) {
  carrito.agregar({
    slug: p.slug,
    nombre: p.nombre,
    precio: p.precio,
    unidad: p.unidad,
    cantidad: p.unidad.cantidadMinima,
    imagen: p.imagen?.key ?? null,
  })
  agregado.value = `Agregaste ${p.nombre} al carrito.`
}

const titulo = computed(() => {
  const c = categorias.value.find((x) => x.slug === filtros.value.categoria)
  if (c) return c.nombre
  return filtros.value.q ? `Resultados para “${filtros.value.q}”` : 'Productos'
})
useHead({ title: titulo })

onMounted(cargar)
</script>

<template>
  <section class="contenedor pagina">
    <h1>{{ titulo }}</h1>
    <SelectorSucursal
      v-if="lista && pedir"
      :sucursales="sucursales"
      :actual="actual?.id"
      @elegir="alElegir"
    />
    <DialogoCambioSucursal
      :abierto="pendiente !== null"
      :sucursal="nombrePendiente"
      :productos="carrito.carrito.value.lineas.length"
      :trabajando="revisandoCambio"
      @conservar="conservar"
      @vaciar="vaciarYCambiar"
      @cancelar="cancelarCambio"
    />
    <div v-if="quitadas.length" class="catalogo__quitadas" role="status" data-testid="quitadas">
      <p>Cambiamos de sucursal. Estos productos no están disponibles aquí y los quitamos del carrito:</p>
      <ul>
        <li v-for="n in quitadas" :key="n">{{ n }}</li>
      </ul>
    </div>
    <template v-else>
      <FiltrosCatalogo
        :filtros="filtros"
        :categorias="categorias"
        :marcas="marcas"
        @cambiar="aplicar"
      />

      <div v-if="error" class="catalogo__error" role="alert">
        <p>No pudimos cargar el catálogo. Intenta de nuevo en unos momentos.</p>
        <button type="button" class="boton" @click="refresh()">Reintentar</button>
      </div>

      <div v-else-if="data && productos.length === 0" class="catalogo__vacio" data-testid="sin-resultados">
        <p><strong>No encontramos productos con esos filtros.</strong></p>
        <ul>
          <li>Revisa cómo está escrita la búsqueda o usa menos palabras.</li>
          <li>Prueba con otra categoría o marca.</li>
        </ul>
        <button v-if="hayFiltros(filtros)" type="button" class="boton" @click="limpiar">
          Limpiar filtros
        </button>
      </div>

      <template v-else-if="data">
        <p class="solo-lectores" role="status">{{ agregado }}</p>
        <p class="catalogo__total" aria-live="polite">
          {{ total === 1 ? '1 producto' : `${total} productos` }}
        </p>
        <ul class="catalogo__rejilla">
          <li v-for="p in productos" :key="p.slug">
            <TarjetaProducto
              :producto="p"
              :origen="imagesOrigin"
              :umbral="tienda?.umbralPocasExistencias ?? 0"
              @agregar="agregar"
            />
          </li>
        </ul>
        <div v-if="hayMas" class="catalogo__mas">
          <button
            type="button"
            class="boton"
            :disabled="cargando"
            data-testid="cargar-mas"
            @click="cargarMas"
          >
            {{ cargando ? 'Cargando…' : 'Cargar más' }}
          </button>
        </div>
      </template>
    </template>
  </section>
</template>

<style scoped>
.catalogo__rejilla {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: var(--space-4);
  margin: 0;
  padding: 0;
  list-style: none;
}
@media (min-width: 640px) {
  .catalogo__rejilla {
    grid-template-columns: repeat(3, minmax(0, 1fr));
  }
}
@media (min-width: 1024px) {
  .catalogo__rejilla {
    grid-template-columns: repeat(4, minmax(0, 1fr));
  }
}
.catalogo__quitadas {
  padding: var(--space-2) var(--space-3);
  border-radius: var(--radius-md);
  background: var(--surface-sunken);
}
.catalogo__total {
  color: var(--text-muted);
}
.catalogo__mas {
  display: flex;
  justify-content: center;
  margin-block: var(--space-6, 2rem);
}
.boton {
  min-height: var(--size-control);
  padding: 0 var(--space-4);
  border: 1px solid var(--border-strong);
  border-radius: var(--radius-md);
  background: var(--surface);
  color: var(--text);
  font-weight: 600;
  cursor: pointer;
}
</style>
