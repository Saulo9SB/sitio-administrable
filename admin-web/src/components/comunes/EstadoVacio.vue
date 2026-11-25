<script setup lang="ts">
/** Estado vacío: dice qué pasa y qué hacer, con una acción opcional (slot `acciones`). */
withDefaults(defineProps<{ titulo: string; descripcion?: string; icono?: string }>(), {
  descripcion: undefined,
  icono: 'pi-inbox',
})
</script>

<template>
  <div class="estado-vacio" role="status">
    <i class="pi" :class="icono" aria-hidden="true" />
    <p class="estado-vacio__titulo">{{ titulo }}</p>
    <p v-if="descripcion" class="texto-secundario">{{ descripcion }}</p>
    <div v-if="$slots.acciones" class="estado-vacio__acciones"><slot name="acciones" /></div>
  </div>
</template>

<style scoped>
.estado-vacio {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 0.5rem;
  max-width: 28rem;
  margin: 2rem auto;
  text-align: center;
}
.estado-vacio > .pi {
  font-size: 2rem;
  color: var(--text-muted);
}
.estado-vacio p {
  margin: 0;
}
.estado-vacio__titulo {
  font-weight: 600;
  font-size: 1.0625rem;
}
.estado-vacio__acciones {
  margin-top: 0.5rem;
  display: flex;
  gap: 0.5rem;
  flex-wrap: wrap;
  justify-content: center;
}
</style>
