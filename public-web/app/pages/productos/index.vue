<script setup lang="ts">
// El listado del catálogo llega con PUB-018; aquí ya se elige la sucursal (PUB-016).
useHead({ title: 'Productos' })

const { sucursales, actual, pedir, lista, cargar, elegir, cambiar } = useSucursal()
onMounted(cargar)
</script>

<template>
  <section class="contenedor pagina">
    <h1>Productos</h1>
    <SelectorSucursal
      v-if="lista && pedir"
      :sucursales="sucursales"
      :actual="actual?.id"
      @elegir="elegir"
    />
    <template v-else-if="lista">
      <p v-if="actual" class="sucursal-actual" data-testid="sucursal-actual">
        Comprando en <strong>{{ actual.nombre }}</strong>
        <button v-if="sucursales.length > 1" type="button" class="enlace" @click="cambiar">
          Cambiar
        </button>
      </p>
      <p>Muy pronto podrás ver aquí nuestro catálogo.</p>
    </template>
  </section>
</template>

<style scoped>
.sucursal-actual {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--space-2);
}
.enlace {
  min-height: var(--size-touch);
  padding: 0 var(--space-2);
  border: 0;
  background: transparent;
  color: var(--primary);
  text-decoration: underline;
  font: inherit;
  cursor: pointer;
}
</style>
