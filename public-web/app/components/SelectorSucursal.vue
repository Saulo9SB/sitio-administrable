<script setup lang="ts">
import type { SucursalOpcion } from '../utils/sucursal'

/** PUB-016: elección de sucursal antes del catálogo. Botones grandes, uno por sucursal. */
defineProps<{ sucursales: SucursalOpcion[]; actual?: string | null }>()
const emit = defineEmits<{ elegir: [id: string] }>()
</script>

<template>
  <section class="selector-sucursal" aria-labelledby="titulo-sucursal" data-testid="selector-sucursal">
    <h2 id="titulo-sucursal">¿En qué sucursal quieres comprar?</h2>
    <p class="selector-sucursal__ayuda">Así te mostramos lo que hay disponible en esa tienda.</p>
    <ul>
      <li v-for="s in sucursales" :key="s.id">
        <button
          type="button"
          class="selector-sucursal__opcion"
          :aria-pressed="actual === s.id"
          :data-testid="`sucursal-${s.abreviatura}`"
          @click="emit('elegir', s.id)"
        >
          <strong>{{ s.nombre }}</strong>
          <span v-if="s.direccion">{{ s.direccion }}</span>
        </button>
      </li>
    </ul>
  </section>
</template>

<style scoped>
.selector-sucursal ul {
  display: grid;
  gap: var(--space-2);
  margin: 0;
  padding: 0;
  list-style: none;
}
.selector-sucursal__ayuda {
  color: var(--text-muted);
}
.selector-sucursal__opcion {
  display: grid;
  gap: var(--space-1);
  width: 100%;
  min-height: var(--size-touch);
  padding: var(--space-3);
  border: 1px solid var(--border-strong);
  border-radius: var(--radius-md);
  background: var(--surface);
  color: var(--text);
  text-align: left;
  font: var(--text-body);
  cursor: pointer;
}
.selector-sucursal__opcion:hover {
  background: var(--surface-sunken);
}
.selector-sucursal__opcion[aria-pressed='true'] {
  border-color: var(--primary);
  background: var(--primary-soft);
}
.selector-sucursal__opcion span {
  color: var(--text-muted);
}
</style>
