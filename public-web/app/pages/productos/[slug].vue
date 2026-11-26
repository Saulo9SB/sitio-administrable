<script setup lang="ts">
import { maximoValido } from '../../utils/cantidad'
import {
  descripcionSeo,
  estadoExistencia,
  formatearPrecio,
  type ProductoDetalle,
} from '../../utils/catalogo'
import { urlImagen } from '../../utils/imagenes'

/**
 * PUB-020: ficha de producto. Galería, descripción, cantidad con las reglas de su unidad y
 * "Agregar al carrito". Se pinta en el servidor con meta Open Graph del producto. Si el producto
 * no existe o ya no se vende, un 404 amable con enlace al catálogo.
 */
const route = useRoute()
const slug = computed(() => String(route.params.slug))
const { imagesOrigin } = useRuntimeConfig().public
const { actual } = useSucursal()
const { data: tienda } = useTienda()
const carrito = useCarrito()

const { data: producto, error } = await useFetch<ProductoDetalle>(() => `/api/products/${slug.value}`, {
  query: computed(() => ({ sucursal: actual.value?.id })),
})

const noEncontrado = computed(() => error.value?.statusCode === 404)
const estado = computed(() =>
  producto.value ? estadoExistencia(producto.value, tienda.value?.umbralPocasExistencias ?? 0) : 'agotado',
)
const regla = computed(() =>
  producto.value
    ? {
        minimo: producto.value.unidad.cantidadMinima,
        incremento: producto.value.unidad.incremento,
        decimales: producto.value.unidad.decimales,
        unidad: producto.value.unidad.abreviatura,
      }
    : null,
)
const cantidad = ref(1)
watch(
  producto,
  (p) => {
    if (p) cantidad.value = p.unidad.cantidadMinima
  },
  { immediate: true },
)
const maximo = computed(() => (producto.value && regla.value ? maximoValido(regla.value, producto.value.disponible) : null))
const agregado = ref('')

function agregar() {
  const p = producto.value
  if (!p || estado.value === 'agotado') return
  carrito.agregar({
    slug: p.slug,
    nombre: p.nombre,
    precio: p.precio,
    unidad: p.unidad,
    cantidad: cantidad.value,
    imagen: p.imagenes[0]?.key ?? null,
  })
  agregado.value = `Agregaste ${cantidad.value} ${p.unidad.abreviatura} de ${p.nombre} al carrito.`
}

useHead({ title: computed(() => (producto.value ? producto.value.nombre : 'Producto no encontrado')) })
useSeoMeta({
  description: () => (producto.value ? descripcionSeo(producto.value) : undefined),
  ogTitle: () => producto.value?.nombre,
  ogDescription: () => (producto.value ? descripcionSeo(producto.value) : undefined),
  ogType: 'website',
  ogImage: () =>
    producto.value?.imagenes[0] && imagesOrigin ? urlImagen(imagesOrigin, producto.value.imagenes[0].key, 1600) : undefined,
  ogImageAlt: () => producto.value?.imagenes[0]?.alt,
  robots: () => (noEncontrado.value ? 'noindex' : undefined),
})
</script>

<template>
  <section class="contenedor pagina">
    <div v-if="noEncontrado" class="ficha__no-encontrado" data-testid="producto-no-encontrado">
      <h1>No encontramos este producto</h1>
      <p>Puede que ya no esté a la venta o que el enlace esté incompleto.</p>
      <NuxtLink to="/productos" class="boton">Ver el catálogo</NuxtLink>
    </div>

    <div v-else-if="error" role="alert">
      <h1>No pudimos cargar el producto</h1>
      <p>Intenta de nuevo en unos momentos.</p>
    </div>

    <article v-else-if="producto" class="ficha">
      <GaleriaProducto :imagenes="producto.imagenes" :origen="imagesOrigin" :nombre="producto.nombre" />
      <div class="ficha__datos">
        <p v-if="producto.categorias[0]" class="ficha__categoria">
          <NuxtLink :to="{ path: '/productos', query: { categoria: producto.categorias[0].slug } }">
            {{ producto.categorias[0].nombre }}
          </NuxtLink>
        </p>
        <h1>{{ producto.nombre }}</h1>
        <p class="ficha__precio" data-testid="precio">
          {{ formatearPrecio(producto.precio) }} / {{ producto.unidad.abreviatura }}
        </p>
        <p v-if="estado === 'agotado'" class="ficha__estado" data-testid="estado">Agotado en esta sucursal</p>
        <p v-else-if="estado === 'pocas'" class="ficha__estado ficha__estado--pocas" data-testid="estado">
          Últimas {{ producto.disponible }} {{ producto.unidad.abreviatura }}
        </p>

        <form v-if="estado !== 'agotado' && regla && maximo" class="ficha__compra" @submit.prevent="agregar">
          <SelectorCantidad v-model="cantidad" :regla="regla" :disponible="producto.disponible" etiqueta="Cantidad" />
          <button type="submit" class="boton boton--principal" data-testid="agregar">Agregar al carrito</button>
        </form>
        <p class="solo-lectores" role="status">{{ agregado }}</p>
        <p v-if="agregado" class="ficha__agregado" aria-hidden="true">
          {{ agregado }} <NuxtLink to="/carrito">Ver carrito</NuxtLink>
        </p>

        <p v-if="producto.descripcionCorta" class="ficha__corta">{{ producto.descripcionCorta }}</p>
        <div v-if="producto.descripcion" class="ficha__descripcion">
          <h2>Descripción</h2>
          <p>{{ producto.descripcion }}</p>
        </div>
        <p v-if="producto.marcas.length" class="ficha__marcas">
          Marca: {{ producto.marcas.map((m) => m.nombre).join(', ') }}
        </p>
      </div>
    </article>
  </section>
</template>

<style scoped>
.ficha {
  display: grid;
  gap: var(--space-6, 2rem);
}
@media (min-width: 768px) {
  .ficha {
    grid-template-columns: 1fr 1fr;
    align-items: start;
  }
}
.ficha__datos {
  display: grid;
  gap: var(--space-3);
  align-content: start;
}
.ficha__datos h1 {
  margin: 0;
}
.ficha__categoria {
  margin: 0;
  font: var(--text-label, inherit);
}
.ficha__precio {
  margin: 0;
  font-size: 1.5rem;
  font-weight: 700;
  font-variant-numeric: tabular-nums;
}
.ficha__estado {
  margin: 0;
  color: var(--text-muted);
}
.ficha__estado--pocas {
  color: var(--warning, var(--accent));
}
.ficha__compra {
  display: grid;
  gap: var(--space-3);
  justify-items: start;
}
/* El texto se conserva tal como lo escribió el negocio (saltos de línea), nunca como HTML. */
.ficha__descripcion p {
  white-space: pre-line;
}
.ficha__no-encontrado {
  display: grid;
  gap: var(--space-3);
  justify-items: start;
}
.boton {
  display: inline-flex;
  align-items: center;
  min-height: var(--size-control);
  padding: 0 var(--space-4);
  border: 1px solid var(--border-strong);
  border-radius: var(--radius-md);
  background: var(--surface);
  color: var(--text);
  font-weight: 600;
  text-decoration: none;
  cursor: pointer;
}
.boton--principal {
  border-color: var(--primary);
  background: var(--primary);
  color: var(--on-primary, #fff);
}
</style>
