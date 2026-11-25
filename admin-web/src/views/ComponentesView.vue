<script setup lang="ts">
import { ref } from 'vue'
import Button from 'primevue/button'
import ConfirmarAccion from '@/components/comunes/ConfirmarAccion.vue'
import EstadoBadge from '@/components/comunes/EstadoBadge.vue'
import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import { ESTADOS, type TipoEstado } from '@/components/comunes/estados'

/**
 * Catálogo de componentes comunes (ADM-006). Solo existe en desarrollo (`/componentes`):
 * documenta cómo se usan y sirve a las pruebas de interfaz.
 */
const tipos = Object.keys(ESTADOS) as TipoEstado[]
const claves = (t: TipoEstado) => Object.keys(ESTADOS[t]) as never[]

const cancelar = ref(false)
const eliminar = ref(false)
const ultimo = ref('')

function alConfirmar(que: string, motivo?: string) {
  ultimo.value = motivo ? `${que}: ${motivo}` : que
  cancelar.value = false
  eliminar.value = false
}
</script>

<template>
  <section class="componentes">
    <h1>Componentes comunes</h1>
    <p class="texto-secundario">Catálogo de referencia (solo en desarrollo).</p>

    <h2>EstadoBadge</h2>
    <p class="texto-secundario">Texto + icono + tono. Pago y entrega siempre por separado.</p>
    <div v-for="t in tipos" :key="t" class="componentes__fila" :data-testid="`estados-${t}`">
      <strong class="componentes__tipo">{{ t }}</strong>
      <EstadoBadge v-for="e in claves(t)" :key="e" :tipo="t" :estado="e" />
    </div>

    <h2>ConfirmarAccion</h2>
    <div class="componentes__fila">
      <Button label="Cancelar pedido" severity="danger" outlined @click="cancelar = true" />
      <Button label="Eliminar sección" severity="danger" outlined @click="eliminar = true" />
      <span v-if="ultimo" data-testid="ultima-confirmacion">Confirmado — {{ ultimo }}</span>
    </div>
    <ConfirmarAccion
      v-model:visible="cancelar"
      titulo="¿Cancelar el pedido F-000231?"
      mensaje="Se regresarán 3 productos al inventario. El cliente verá el pedido como cancelado."
      accion="Cancelar pedido"
      motivo="Motivo (obligatorio)"
      @confirmar="(m) => alConfirmar('Cancelar pedido', m)"
    />
    <ConfirmarAccion
      v-model:visible="eliminar"
      titulo="¿Eliminar la sección «Nuestros servicios»?"
      mensaje="Se eliminarán también sus 6 imágenes. No se puede deshacer."
      accion="Eliminar sección"
      @confirmar="alConfirmar('Eliminar sección')"
    />

    <h2>EstadoVacio</h2>
    <EstadoVacio
      titulo="Sin pedidos por atender"
      descripcion="Te avisamos con sonido cuando llegue uno."
      icono="pi-check-circle"
    />
  </section>
</template>

<style scoped>
.componentes h2 {
  margin: 2rem 0 0.25rem;
  font-size: 1.125rem;
}
.componentes__fila {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem;
  margin: 0.75rem 0;
}
.componentes__tipo {
  min-width: 5rem;
  text-transform: capitalize;
}
</style>
