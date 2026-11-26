<script setup lang="ts">
import { MAXIMO_POR_LINEA } from '../utils/cantidad'
import { aplicarValidacion, type LineaValidada } from '../utils/carrito'
import { formatearPrecio } from '../utils/catalogo'

/**
 * PUB-022/PUB-023: carrito con cambiar, quitar y vaciar. Al abrirlo se revisa contra los precios y
 * existencias actuales (POST /api/cart/validate); lo que cambió se explica y el carrito se conserva.
 */
useHead({ title: 'Carrito' })
const { carrito, aviso, subtotal, cambiar, quitar, vaciar, reemplazar } = useCarrito()
const { data: tienda } = useTienda()
const cerrada = computed(() => tienda.value?.abierta === false)

const cambios = ref<string[]>([])
const noDisponibles = ref<string[]>([])
const revisando = ref(false)

async function revisar() {
  const c = carrito.value
  if (!c.sucursalId || c.lineas.length === 0) return
  revisando.value = true
  try {
    const r = await $fetch<{ lineas: LineaValidada[]; hayCambios: boolean }>('/api/cart/validate', {
      method: 'POST',
      body: {
        sucursal: c.sucursalId,
        lineas: c.lineas.map((l) => ({ slug: l.slug, cantidad: l.cantidad, precio: l.precio })),
      },
    })
    const aplicado = aplicarValidacion(carrito.value, r.lineas)
    reemplazar(aplicado.carrito)
    cambios.value = aplicado.mensajes
    noDisponibles.value = aplicado.noDisponibles
  } catch {
    // Sin revisión no se bloquea el carrito: el pedido recalcula todo en el servidor.
  } finally {
    revisando.value = false
  }
}

function quitarLinea(slug: string) {
  quitar(slug)
  noDisponibles.value = noDisponibles.value.filter((s) => s !== slug)
}

onMounted(revisar)
</script>

<template>
  <section class="contenedor pagina">
    <h1>Carrito</h1>
    <p v-if="aviso" class="carrito__aviso" role="status">{{ aviso }}</p>
    <div v-if="cambios.length" class="carrito__aviso" role="status" data-testid="cambios-carrito">
      <p><strong>Algunos productos cambiaron desde que los agregaste:</strong></p>
      <ul>
        <li v-for="m in cambios" :key="m">{{ m }}</li>
      </ul>
    </div>

    <template v-if="carrito.lineas.length">
      <ul class="carrito__lineas" :aria-busy="revisando">
        <li
          v-for="l in carrito.lineas"
          :key="l.slug"
          class="carrito__linea"
          :class="{ 'carrito__linea--no-disponible': noDisponibles.includes(l.slug) }"
          data-testid="linea-carrito"
        >
          <NuxtLink :to="`/productos/${l.slug}`" class="carrito__nombre">{{ l.nombre }}</NuxtLink>
          <template v-if="noDisponibles.includes(l.slug)">
            <span class="carrito__etiqueta">Ya no disponible</span>
          </template>
          <template v-else>
            <span class="carrito__precio">{{ formatearPrecio(l.precio) }} / {{ l.unidad.abreviatura }}</span>
            <SelectorCantidad
              :model-value="l.cantidad"
              :regla="{
                minimo: l.unidad.cantidadMinima,
                incremento: l.unidad.incremento,
                decimales: l.unidad.decimales,
                unidad: l.unidad.abreviatura,
              }"
              :disponible="MAXIMO_POR_LINEA"
              :etiqueta="`Cantidad de ${l.nombre}`"
              @update:model-value="(v: number) => cambiar(l.slug, v)"
            />
          </template>
          <button type="button" class="carrito__quitar" @click="quitarLinea(l.slug)">
            Quitar<span class="solo-lectores"> {{ l.nombre }}</span>
          </button>
        </li>
      </ul>
      <p class="carrito__subtotal">
        Subtotal: <strong>{{ formatearPrecio(subtotal) }}</strong>
      </p>
      <p class="carrito__nota">Informativo: el total final, con el envío, se calcula al confirmar el pedido.</p>
      <p v-if="cerrada" class="carrito__aviso" data-testid="tienda-cerrada-carrito">
        La tienda en línea está cerrada{{ tienda?.mensajeCerrada ? `: ${tienda.mensajeCerrada}` : '.' }} Tu carrito se
        guarda para cuando abra.
      </p>
      <div class="carrito__acciones">
        <NuxtLink v-if="!cerrada" to="/checkout" class="carrito__continuar" data-testid="continuar">Continuar</NuxtLink>
        <button v-else type="button" class="carrito__continuar" disabled data-testid="continuar">Continuar</button>
        <button type="button" class="carrito__quitar" @click="vaciar">Vaciar carrito</button>
      </div>
    </template>
    <div v-else class="carrito__vacio" data-testid="carrito-vacio">
      <p>Tu carrito está vacío.</p>
      <NuxtLink to="/productos" class="carrito__continuar">Ver productos</NuxtLink>
    </div>
  </section>
</template>

<style scoped>
.carrito__lineas {
  display: grid;
  gap: var(--space-4);
  margin: 0;
  padding: 0;
  list-style: none;
}
.carrito__linea {
  display: grid;
  gap: var(--space-2);
  padding-bottom: var(--space-4);
  border-bottom: 1px solid var(--border);
}
.carrito__linea--no-disponible .carrito__nombre {
  color: var(--text-muted);
  text-decoration: line-through;
}
.carrito__etiqueta {
  justify-self: start;
  padding: 0 var(--space-2);
  border-radius: var(--radius-full);
  background: var(--surface-sunken);
  font: var(--text-label, inherit);
}
.carrito__nombre {
  font-weight: 600;
  color: var(--text);
}
.carrito__precio {
  color: var(--text-muted);
}
.carrito__subtotal {
  font-size: 1.125rem;
}
.carrito__quitar {
  justify-self: start;
  min-height: var(--size-touch);
  padding: 0 var(--space-2);
  border: 0;
  background: transparent;
  color: var(--primary);
  text-decoration: underline;
  font: inherit;
  cursor: pointer;
}
.carrito__nota {
  margin-top: 0;
  color: var(--text-muted);
}
.carrito__acciones {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--space-3);
}
.carrito__continuar {
  display: inline-flex;
  align-items: center;
  min-height: var(--size-control);
  padding: 0 var(--space-6, 2rem);
  border: 0;
  border-radius: var(--radius-md);
  background: var(--primary);
  color: var(--on-primary, #fff);
  font: inherit;
  font-weight: 700;
  text-decoration: none;
  cursor: pointer;
}
.carrito__continuar:disabled {
  background: var(--surface-sunken);
  color: var(--text-muted);
  cursor: not-allowed;
}
.carrito__vacio {
  display: grid;
  gap: var(--space-3);
  justify-items: start;
}
.carrito__aviso {
  padding: var(--space-2) var(--space-3);
  border-radius: var(--radius-md);
  background: var(--surface-sunken);
}
.carrito__aviso ul {
  margin: var(--space-1) 0 0;
}
</style>
