<script setup lang="ts">
import { MapPin, Store } from 'lucide-vue-next'

/**
 * PUB-017: franja bajo el encabezado con la sucursal elegida (y "Cambiar") y, si la tienda está
 * cerrada, el aviso con el mensaje que configuró el negocio.
 */
defineProps<{
  sucursal: string | null
  puedeCambiar: boolean
  abierta: boolean
  mensajeCerrada: string | null
}>()
const emit = defineEmits<{ cambiar: [] }>()
</script>

<template>
  <div class="aviso-tienda">
    <p v-if="!abierta" class="aviso-tienda__cerrada contenedor" role="status" data-testid="tienda-cerrada">
      <Store aria-hidden="true" :size="18" />
      <span>
        <strong>La tienda en línea está cerrada.</strong>
        {{ mensajeCerrada || 'Por ahora no recibimos pedidos.' }}
      </span>
    </p>
    <p v-if="sucursal" class="aviso-tienda__sucursal contenedor" data-testid="sucursal-encabezado">
      <MapPin aria-hidden="true" :size="16" />
      <span>Sucursal: <strong>{{ sucursal }}</strong></span>
      <button v-if="puedeCambiar" type="button" class="aviso-tienda__cambiar" @click="emit('cambiar')">
        Cambiar<span class="solo-lectores"> de sucursal</span>
      </button>
    </p>
  </div>
</template>

<style scoped>
.aviso-tienda p {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--space-2);
  margin: 0 auto;
  padding-block: var(--space-1);
  font: var(--text-small, inherit);
}
.aviso-tienda__cerrada {
  background: var(--warning-soft, var(--surface-sunken));
  color: var(--text);
}
.aviso-tienda__sucursal {
  color: var(--text-muted);
}
.aviso-tienda__cambiar {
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
