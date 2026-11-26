<script setup lang="ts">
import { MAXIMO_POR_LINEA } from '../utils/cantidad'
import { formatearPrecio } from '../utils/catalogo'

/** PUB-022: carrito con cambiar, quitar y vaciar. El checkout llega en tareas posteriores. */
useHead({ title: 'Carrito' })
const { carrito, aviso, subtotal, cambiar, quitar, vaciar } = useCarrito()
</script>

<template>
  <section class="contenedor pagina">
    <h1>Carrito</h1>
    <p v-if="aviso" class="carrito__aviso" role="status">{{ aviso }}</p>

    <template v-if="carrito.lineas.length">
      <ul class="carrito__lineas">
        <li v-for="l in carrito.lineas" :key="l.slug" class="carrito__linea" data-testid="linea-carrito">
          <NuxtLink :to="`/productos/${l.slug}`" class="carrito__nombre">{{ l.nombre }}</NuxtLink>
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
          <button type="button" class="carrito__quitar" @click="quitar(l.slug)">
            Quitar<span class="solo-lectores"> {{ l.nombre }}</span>
          </button>
        </li>
      </ul>
      <p class="carrito__subtotal">
        Subtotal: <strong>{{ formatearPrecio(subtotal) }}</strong>
      </p>
      <button type="button" class="carrito__quitar" @click="vaciar">Vaciar carrito</button>
    </template>
    <template v-else>
      <p>Tu carrito está vacío.</p>
      <NuxtLink to="/productos">Ver productos</NuxtLink>
    </template>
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
.carrito__aviso {
  padding: var(--space-2) var(--space-3);
  border-radius: var(--radius-md);
  background: var(--surface-sunken);
}
</style>
