<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'

/**
 * PUB-024: confirmación explícita al cambiar de sucursal con productos en el carrito. Las
 * existencias son de cada sucursal, así que se elige: conservar lo que la nueva puede surtir,
 * vaciar el carrito o cancelar (la sucursal no cambia). `<dialog>` modal nativo: atrapa el foco y
 * Escape equivale a cancelar.
 */
const props = defineProps<{ abierto: boolean; sucursal: string; productos: number; trabajando?: boolean }>()
const emit = defineEmits<{ conservar: []; vaciar: []; cancelar: [] }>()
const dialogo = ref<HTMLDialogElement>()

watch(
  () => props.abierto,
  async (valor) => {
    await nextTick()
    const d = dialogo.value
    if (!d) return
    if (valor && !d.open) d.showModal?.()
    if (!valor && d.open) d.close?.()
  },
  { immediate: true },
)
</script>

<template>
  <dialog
    ref="dialogo"
    class="dialogo"
    aria-labelledby="titulo-cambio-sucursal"
    data-testid="dialogo-cambio-sucursal"
    @cancel.prevent="emit('cancelar')"
  >
    <h2 id="titulo-cambio-sucursal">¿Cambiar a {{ sucursal }}?</h2>
    <p>
      Tienes {{ productos === 1 ? '1 producto' : `${productos} productos` }} en el carrito. Cada sucursal tiene sus
      propias existencias: algunos podrían no estar disponibles en {{ sucursal }}.
    </p>
    <div class="dialogo__acciones">
      <button
        type="button"
        class="dialogo__principal"
        :disabled="trabajando"
        data-testid="conservar"
        @click="emit('conservar')"
      >
        {{ trabajando ? 'Revisando…' : 'Conservar los disponibles' }}
      </button>
      <button type="button" :disabled="trabajando" data-testid="vaciar" @click="emit('vaciar')">Vaciar el carrito</button>
      <button type="button" :disabled="trabajando" data-testid="cancelar" @click="emit('cancelar')">
        Cancelar y seguir en mi sucursal
      </button>
    </div>
  </dialog>
</template>

<style scoped>
.dialogo {
  max-width: min(32rem, calc(100vw - 2rem));
  padding: var(--space-4);
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  background: var(--surface);
  color: var(--text);
}
.dialogo::backdrop {
  background: rgb(0 0 0 / 0.5);
}
.dialogo h2 {
  margin-top: 0;
}
.dialogo__acciones {
  display: grid;
  gap: var(--space-2);
}
.dialogo__acciones button {
  min-height: var(--size-touch);
  padding: 0 var(--space-3);
  border: 1px solid var(--border-strong);
  border-radius: var(--radius-md);
  background: var(--surface);
  color: var(--text);
  font: inherit;
  font-weight: 600;
  cursor: pointer;
}
.dialogo__acciones .dialogo__principal {
  border-color: var(--primary);
  background: var(--primary);
  color: var(--on-primary, #fff);
}
</style>
