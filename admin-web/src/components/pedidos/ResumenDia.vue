<script setup lang="ts">
import { ref, watch } from 'vue'

import { api } from '@/api/http'
import { ETIQUETA_METODO, hoyNegocio } from './filtros'

/**
 * ADM-035: resumen del día (API-059). Tarjetas con pedidos, total, cobrado y pendientes, y el total
 * por método de pago. Un día sin pedidos muestra ceros; si la API falla se avisa sin romper la lista.
 */
interface ResumenDiaApi {
  fecha: string
  pedidos: number
  cancelados: number
  total: number
  cobrado: number
  pendientesPago: number
  pendientesEntrega: number
  porMetodo: { metodo: string; pedidos: number; total: number }[]
}

const vacio = (fecha: string): ResumenDiaApi => ({
  fecha,
  pedidos: 0,
  cancelados: 0,
  total: 0,
  cobrado: 0,
  pendientesPago: 0,
  pendientesEntrega: 0,
  porMetodo: [],
})

const fecha = ref(hoyNegocio())
const resumen = ref<ResumenDiaApi>(vacio(fecha.value))
const cargando = ref(false)
const error = ref(false)

async function cargar() {
  cargando.value = true
  error.value = false
  try {
    resumen.value = {
      ...vacio(fecha.value),
      ...(await api<ResumenDiaApi>(`/orders/summary?fecha=${fecha.value}`)),
    }
  } catch {
    resumen.value = vacio(fecha.value)
    error.value = true
  } finally {
    cargando.value = false
  }
}

watch(fecha, () => void cargar(), { immediate: true })
defineExpose({ cargar })

const moneda = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })
</script>

<template>
  <section
    class="resumen-dia"
    aria-labelledby="titulo-resumen"
    :aria-busy="cargando"
    data-testid="resumen-dia"
  >
    <header class="resumen-dia__encabezado">
      <h2 id="titulo-resumen">Resumen del día</h2>
      <label class="resumen-dia__fecha">
        <input
          v-model="fecha"
          type="date"
          :max="hoyNegocio()"
          aria-label="Fecha del resumen"
          data-testid="fecha-resumen"
        />
      </label>
    </header>
    <p v-if="error" class="resumen-dia__error" role="status" data-testid="error-resumen">
      No pudimos cargar el resumen.
      <button type="button" class="resumen-dia__reintentar" @click="cargar">Reintentar</button>
    </p>
    <div class="resumen-dia__tarjetas">
      <div class="resumen-dia__tarjeta" data-testid="tarjeta-pedidos">
        <span class="resumen-dia__etiqueta">Pedidos</span>
        <strong class="resumen-dia__valor">{{ resumen.pedidos }}</strong>
        <small v-if="resumen.cancelados" class="texto-secundario"
          >{{ resumen.cancelados }} cancelados</small
        >
      </div>
      <div class="resumen-dia__tarjeta" data-testid="tarjeta-total">
        <span class="resumen-dia__etiqueta">Total</span>
        <strong class="resumen-dia__valor">{{ moneda.format(resumen.total) }}</strong>
        <small class="texto-secundario">Cobrado {{ moneda.format(resumen.cobrado) }}</small>
      </div>
      <div class="resumen-dia__tarjeta" data-testid="tarjeta-pendientes-pago">
        <span class="resumen-dia__etiqueta">Pendientes de pago</span>
        <strong class="resumen-dia__valor">{{ resumen.pendientesPago }}</strong>
      </div>
      <div class="resumen-dia__tarjeta" data-testid="tarjeta-pendientes-entrega">
        <span class="resumen-dia__etiqueta">Por entregar</span>
        <strong class="resumen-dia__valor">{{ resumen.pendientesEntrega }}</strong>
      </div>
    </div>
    <ul v-if="resumen.porMetodo.length" class="resumen-dia__metodos" data-testid="por-metodo">
      <li v-for="m in resumen.porMetodo" :key="m.metodo">
        {{ ETIQUETA_METODO[m.metodo] ?? m.metodo }}: <strong>{{ moneda.format(m.total) }}</strong>
        <span class="texto-secundario">
          · {{ m.pedidos }} {{ m.pedidos === 1 ? 'pedido' : 'pedidos' }}</span
        >
      </li>
    </ul>
  </section>
</template>

<style scoped>
.resumen-dia {
  margin-block: 1rem;
}
.resumen-dia__encabezado {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
}
.resumen-dia__encabezado h2 {
  margin: 0;
  font-size: 1.125rem;
}
.resumen-dia__fecha input {
  min-height: 2.5rem;
  padding: 0 0.5rem;
  border: 1px solid var(--p-inputtext-border-color, #cbd5e1);
  border-radius: 6px;
  font: inherit;
}
.resumen-dia__tarjetas {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(11rem, 1fr));
  gap: 0.75rem;
  margin-top: 0.75rem;
}
.resumen-dia__tarjeta {
  display: grid;
  gap: 0.25rem;
  padding: 0.75rem 1rem;
  border: 1px solid var(--p-content-border-color, #e2e8f0);
  border-radius: 8px;
}
.resumen-dia__etiqueta {
  font-size: 0.8125rem;
  font-weight: 600;
}
.resumen-dia__valor {
  font-size: 1.5rem;
  font-variant-numeric: tabular-nums;
}
.resumen-dia__metodos {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem 1.5rem;
  margin: 0.75rem 0 0;
  padding: 0;
  list-style: none;
}
.resumen-dia__error {
  margin: 0.5rem 0 0;
}
.resumen-dia__reintentar {
  border: 0;
  background: transparent;
  color: var(--p-primary-color, inherit);
  text-decoration: underline;
  font: inherit;
  cursor: pointer;
}
</style>
