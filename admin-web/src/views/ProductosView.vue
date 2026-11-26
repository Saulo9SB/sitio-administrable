<script setup lang="ts">
import { ref } from 'vue'
import Button from 'primevue/button'

import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import AltaRapidaProducto from '@/components/productos/AltaRapidaProducto.vue'

/**
 * Productos. ADM-022: alta rápida (nombre + imagen) que abre el formulario completo del borrador.
 * La lista con búsqueda, filtros y lector de código de barras llega con ADM-021.
 */
const alta = ref(false)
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

    <EstadoVacio
      titulo="La lista de productos llega pronto"
      descripcion="Mientras tanto puedes dar de alta productos con el botón Nuevo producto."
    />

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
</style>
