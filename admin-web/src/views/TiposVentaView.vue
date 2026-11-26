<script setup lang="ts">
import { onMounted, ref } from 'vue'
import Message from 'primevue/message'
import Tag from 'primevue/tag'

import { api } from '@/api/http'

/**
 * ADM-038: tipos de venta (API-066). En v1 solo existe Contado (por omisión, PUE); Crédito se ve
 * en solo lectura con la etiqueta "Próximamente" hasta que se habilite.
 */
interface TipoVenta {
  id: string
  clave: string
  nombre: string
  esCredito: boolean
  diasCredito: number
  metodoPagoSat: string
  formaPagoSat: string | null
  activo: boolean
  porOmision: boolean
}

const tipos = ref<TipoVenta[]>([])
const error = ref('')

onMounted(async () => {
  try {
    tipos.value = await api<TipoVenta[]>('/sale-types')
  } catch {
    error.value = 'No se pudieron cargar los tipos de venta.'
  }
})
</script>

<template>
  <section class="vista tipos-venta">
    <h1>Tipos de venta</h1>
    <p class="texto-secundario">
      El tipo de venta define el método de pago de la factura: contado se factura en una sola
      exhibición (PUE).
    </p>
    <Message v-if="error" severity="error" role="alert">{{ error }}</Message>
    <ul class="tipos">
      <li v-for="t in tipos" :key="t.id" class="tipo" :data-testid="`tipo-${t.clave}`">
        <div class="tipo__titulo">
          <strong>{{ t.nombre }}</strong>
          <Tag v-if="t.porOmision" value="Por omisión" severity="success" />
          <Tag
            v-if="t.esCredito && !t.activo"
            value="Próximamente"
            severity="secondary"
            data-testid="proximamente"
          />
        </div>
        <dl>
          <dt>Clave</dt>
          <dd>{{ t.clave }}</dd>
          <dt>Método de pago SAT</dt>
          <dd>
            {{ t.metodoPagoSat
            }}{{
              t.metodoPagoSat === 'PPD' ? ' (parcialidades o diferido)' : ' (una sola exhibición)'
            }}
          </dd>
          <template v-if="t.esCredito">
            <dt>Días de crédito</dt>
            <dd>{{ t.diasCredito }}</dd>
          </template>
        </dl>
        <p v-if="t.esCredito && !t.activo" class="texto-secundario">
          Las ventas a crédito llegarán en una versión posterior (límite, saldo y complementos de
          pago).
        </p>
      </li>
    </ul>
  </section>
</template>

<style scoped>
.tipos {
  display: grid;
  gap: 1rem;
  max-width: 40rem;
  margin: 0;
  padding: 0;
  list-style: none;
}
.tipo {
  padding: 1rem;
  border: 1px solid var(--p-content-border-color);
  border-radius: 0.5rem;
}
.tipo__titulo {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem;
}
dl {
  display: grid;
  grid-template-columns: max-content 1fr;
  gap: 0.25rem 1rem;
  margin: 0.75rem 0 0;
}
dt {
  color: var(--p-text-muted-color);
}
dd {
  margin: 0;
}
</style>
