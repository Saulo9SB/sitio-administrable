<script setup lang="ts" generic="T extends TipoEstado">
import { computed } from 'vue'
import { estadoDe, type ClaveEstado, type TipoEstado } from './estados'

/**
 * Badge de estado: texto + icono + tono, siempre los tres (sistema de diseño, StatusBadge).
 * Pago y entrega se muestran siempre en badges separados, nunca combinados.
 */
const props = defineProps<{
  tipo: T
  estado: ClaveEstado<T> & string
}>()

const def = computed(() => estadoDe(props.tipo, props.estado))
</script>

<template>
  <span
    class="estado-badge"
    :class="`estado-badge--${def.tono}`"
    :data-estado="`${tipo}.${estado}`"
  >
    <i class="pi" :class="def.icono" aria-hidden="true" />
    {{ def.texto }}
  </span>
</template>

<style scoped>
.estado-badge {
  display: inline-flex;
  align-items: center;
  gap: 0.25rem;
  padding: 0.125rem 0.5rem;
  border-radius: 4px;
  font-size: 0.8125rem;
  line-height: 1rem;
  font-weight: 600;
  white-space: nowrap;
}
.estado-badge .pi {
  font-size: 0.875rem;
}
.estado-badge--neutral {
  background: var(--neutral-soft);
  color: var(--text-muted);
}
.estado-badge--success {
  background: var(--success-soft);
  color: var(--success-text);
}
.estado-badge--warning {
  background: var(--warning-soft);
  color: var(--warning-text);
}
.estado-badge--danger {
  background: var(--danger-soft);
  color: var(--danger-text);
}
.estado-badge--info {
  background: var(--info-soft);
  color: var(--info-text);
}
.estado-badge--primary {
  background: var(--primary-soft);
  color: var(--primary);
}
.estado-badge--accion {
  background: var(--accent-soft);
  color: var(--accent-text);
  box-shadow: inset 0 0 0 1.5px var(--accent);
}
.estado-badge--nuevo {
  background: var(--accent);
  color: var(--on-accent);
}
</style>
