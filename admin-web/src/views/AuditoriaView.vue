<script setup lang="ts">
import { onMounted, ref } from 'vue'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable from 'primevue/datatable'
import InputText from 'primevue/inputtext'

import { api } from '@/api/http'

/**
 * ADM-012: bitácora de auditoría (API-067). Solo la ve quien tiene `auditoria.ver` (el menú y el
 * router la ocultan; la API responde 403 de todos modos).
 */
interface Renglon {
  id: number
  entidad: string
  entidadId: string
  accion: string
  antes: string | null
  despues: string | null
  usuario: string
  ocurridoAt: string
}

const ACCIONES: Record<string, string> = {
  alta: 'Alta',
  cambio: 'Cambio',
  desactivacion: 'Desactivación',
  reactivacion: 'Reactivación',
  baja: 'Baja',
}

const renglones = ref<Renglon[]>([])
const total = ref(0)
const pagina = ref(1)
const entidad = ref('')
const TAMANO = 50

async function cargar(numero = 1) {
  pagina.value = numero
  const q = new URLSearchParams({ pagina: String(numero), tamano: String(TAMANO) })
  if (entidad.value.trim()) q.set('entidad', entidad.value.trim())
  const r = await api<{ items: Renglon[]; total: number }>(`/audit?${q}`)
  renglones.value = r.items
  total.value = r.total
}

onMounted(() => cargar())

const fecha = (iso: string) =>
  new Intl.DateTimeFormat('es-MX', { dateStyle: 'short', timeStyle: 'medium' }).format(
    new Date(iso),
  )
</script>

<template>
  <section class="vista">
    <h1>Auditoría</h1>
    <form class="filtros" @submit.prevent="cargar(1)">
      <InputText
        v-model="entidad"
        placeholder="Entidad (producto, marca…)"
        aria-label="Filtrar por entidad"
      />
      <Button type="submit" label="Filtrar" severity="secondary" />
    </form>

    <DataTable :value="renglones" data-key="id" data-testid="tabla-auditoria">
      <Column header="Fecha"
        ><template #body="{ data }">{{ fecha(data.ocurridoAt) }}</template></Column
      >
      <Column field="usuario" header="Usuario" />
      <Column header="Acción"
        ><template #body="{ data }">{{ ACCIONES[data.accion] ?? data.accion }}</template></Column
      >
      <Column field="entidad" header="Entidad" />
      <Column header="Cambio">
        <template #body="{ data }">
          <code v-if="data.antes" class="json">{{ data.antes }}</code>
          <span v-if="data.antes && data.despues"> → </span>
          <code v-if="data.despues" class="json">{{ data.despues }}</code>
        </template>
      </Column>
    </DataTable>

    <div class="paginas">
      <Button label="Anterior" text :disabled="pagina === 1" @click="cargar(pagina - 1)" />
      <span>Página {{ pagina }} de {{ Math.max(1, Math.ceil(total / TAMANO)) }}</span>
      <Button
        label="Siguiente"
        text
        :disabled="pagina * TAMANO >= total"
        @click="cargar(pagina + 1)"
      />
    </div>
  </section>
</template>

<style scoped>
.filtros,
.paginas {
  display: flex;
  gap: 0.5rem;
  align-items: center;
  margin: 1rem 0;
}

.json {
  font-size: 0.8rem;
  word-break: break-all;
}
</style>
