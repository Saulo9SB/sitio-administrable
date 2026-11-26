<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable, { type DataTableRowReorderEvent } from 'primevue/datatable'
import Dialog from 'primevue/dialog'
import IconField from 'primevue/iconfield'
import InputIcon from 'primevue/inputicon'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Tag from 'primevue/tag'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ConfirmarAccion from '@/components/comunes/ConfirmarAccion.vue'
import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'

/** ADM-042: catálogo de marcas (API-070). */
export interface Marca {
  id: string
  nombre: string
  slug: string
  activa: boolean
  orden: number
  productos: number
  productosPublicados: number
}

const marcas = ref<Marca[]>([])
const busqueda = ref('')
const cargando = ref(true)
const lista = useErroresFormulario()

const filtradas = computed(() => {
  const q = busqueda.value.trim().toLowerCase()
  return q
    ? marcas.value.filter((m) => m.nombre.toLowerCase().includes(q) || m.slug.includes(q))
    : marcas.value
})

async function cargar() {
  cargando.value = true
  lista.limpiar()
  try {
    marcas.value = await api<Marca[]>('/marcas')
  } catch (e) {
    lista.capturar(e)
  } finally {
    cargando.value = false
  }
}

onMounted(cargar)

// ---- Alta y edición
const dialogo = ref(false)
const editando = ref<Marca>()
const nombre = ref('')
const slug = ref('')
const guardando = ref(false)
const form = useErroresFormulario()

function abrir(marca?: Marca) {
  editando.value = marca
  nombre.value = marca?.nombre ?? ''
  slug.value = marca?.slug ?? ''
  form.limpiar()
  dialogo.value = true
}

async function guardar() {
  form.limpiar()
  if (!nombre.value.trim()) form.fijar('nombre', 'Es obligatorio.')
  if (form.hayErrores.value) return
  guardando.value = true
  try {
    const body = { nombre: nombre.value, slug: slug.value.trim() || null }
    if (editando.value) await api(`/marcas/${editando.value.id}`, { method: 'PUT', body })
    else await api('/marcas', { method: 'POST', body })
    dialogo.value = false
    await cargar()
  } catch (e) {
    form.capturar(e)
  } finally {
    guardando.value = false
  }
}

// ---- Activar y desactivar: con productos publicados se pide confirmación diciendo cuántos.
const confirmar = ref(false)
const porDesactivar = ref<Marca>()

function cambiarEstado(marca: Marca) {
  if (marca.activa && marca.productosPublicados > 0) {
    porDesactivar.value = marca
    confirmar.value = true
    return
  }
  void aplicarEstado(marca, !marca.activa)
}

async function aplicarEstado(marca: Marca, activo: boolean) {
  confirmar.value = false
  try {
    await api(`/marcas/${marca.id}/estado`, { method: 'PATCH', body: { activo } })
    await cargar()
  } catch (e) {
    lista.capturar(e)
  }
}

const mensajeDesactivar = computed(() => {
  const n = porDesactivar.value?.productosPublicados ?? 0
  return (
    `${n} ${n === 1 ? 'producto publicado la tiene' : 'productos publicados la tienen'}. ` +
    'La marca dejará de mostrarse en la tienda y en los filtros, pero los productos la conservan.'
  )
})

// ---- Orden: arrastrar o subir/bajar; se guarda la lista completa.
async function guardarOrden(nuevas: Marca[]) {
  const anterior = marcas.value
  marcas.value = nuevas
  try {
    marcas.value = await api<Marca[]>('/marcas/orden', {
      method: 'PUT',
      body: { ids: nuevas.map((m) => m.id) },
    })
  } catch (e) {
    marcas.value = anterior
    lista.capturar(e)
  }
}

function mover(indice: number, delta: -1 | 1) {
  const destino = indice + delta
  if (destino < 0 || destino >= marcas.value.length) return
  const copia = [...marcas.value]
  ;[copia[indice], copia[destino]] = [copia[destino]!, copia[indice]!]
  void guardarOrden(copia)
}

function alReordenar(e: DataTableRowReorderEvent) {
  void guardarOrden(e.value as Marca[])
}

const buscando = computed(() => busqueda.value.trim() !== '')
</script>

<template>
  <section class="vista marcas">
    <header class="marcas__encabezado">
      <div>
        <h1>Marcas</h1>
        <p class="texto-secundario">
          Las marcas que se muestran en las tarjetas y en el filtro de la tienda.
        </p>
      </div>
      <Button label="Nueva marca" icon="pi pi-plus" data-testid="nueva-marca" @click="abrir()" />
    </header>

    <ResumenErrores
      :errores="[]"
      :general="lista.general.value"
      :reintentar="lista.reintentar.value ? cargar : undefined"
    />

    <IconField class="marcas__buscar">
      <InputIcon class="pi pi-search" />
      <InputText
        v-model="busqueda"
        placeholder="Buscar marca"
        aria-label="Buscar marca"
        data-testid="buscar"
      />
    </IconField>

    <p v-if="cargando">Cargando…</p>
    <EstadoVacio
      v-else-if="marcas.length === 0"
      titulo="Aún no hay marcas"
      descripcion="Agrega las marcas de tus productos para que tus clientes las encuentren."
    />
    <DataTable
      v-else
      :value="filtradas"
      data-key="id"
      :reorderable-rows="!buscando"
      data-testid="tabla-marcas"
      @row-reorder="alReordenar"
    >
      <Column
        v-if="!buscando"
        row-reorder
        header-style="width: 3rem"
        :pt="{ rowReorderIcon: { 'aria-label': 'Arrastrar para ordenar' } }"
      />
      <Column field="nombre" header="Nombre" />
      <Column field="slug" header="Slug" />
      <Column header="Productos">
        <template #body="{ data }">{{ data.productos }}</template>
      </Column>
      <Column header="Estado">
        <template #body="{ data }">
          <Tag
            :value="data.activa ? 'Activa' : 'Inactiva'"
            :severity="data.activa ? 'success' : 'secondary'"
          />
        </template>
      </Column>
      <Column header="Acciones">
        <template #body="{ data, index }">
          <div class="marcas__acciones">
            <Button
              v-if="!buscando"
              icon="pi pi-arrow-up"
              text
              rounded
              :aria-label="`Subir ${data.nombre}`"
              :disabled="index === 0"
              @click="mover(index, -1)"
            />
            <Button
              v-if="!buscando"
              icon="pi pi-arrow-down"
              text
              rounded
              :aria-label="`Bajar ${data.nombre}`"
              :disabled="index === marcas.length - 1"
              @click="mover(index, 1)"
            />
            <Button
              icon="pi pi-pencil"
              text
              rounded
              :aria-label="`Editar ${data.nombre}`"
              @click="abrir(data)"
            />
            <Button
              :label="data.activa ? 'Desactivar' : 'Activar'"
              text
              size="small"
              :data-testid="`estado-${data.slug}`"
              @click="cambiarEstado(data)"
            />
          </div>
        </template>
      </Column>
    </DataTable>

    <Dialog
      v-model:visible="dialogo"
      modal
      :header="editando ? 'Editar marca' : 'Nueva marca'"
      class="marcas__dialogo"
    >
      <form class="marcas__form" @submit.prevent="guardar">
        <ResumenErrores
          :errores="form.resumen.value"
          :general="form.general.value"
          :etiquetas="{ nombre: 'Nombre', slug: 'Slug' }"
        />
        <label for="campo-nombre">Nombre</label>
        <InputText
          id="campo-nombre"
          v-model="nombre"
          maxlength="80"
          :invalid="!!form.de('nombre')"
          data-testid="campo-nombre"
        />
        <small v-if="form.de('nombre')" class="campo__error">{{ form.de('nombre') }}</small>
        <label for="campo-slug">Slug (opcional)</label>
        <InputText
          id="campo-slug"
          v-model="slug"
          maxlength="80"
          placeholder="Se genera del nombre"
          :invalid="!!form.de('slug')"
        />
        <small v-if="form.de('slug')" class="campo__error">{{ form.de('slug') }}</small>
        <Message severity="secondary" size="small" variant="simple"
          >Solo minúsculas, números y guiones. Aparece en la dirección del filtro.</Message
        >
        <div class="marcas__botones">
          <Button type="button" label="Volver" severity="secondary" text @click="dialogo = false" />
          <Button type="submit" label="Guardar" :loading="guardando" data-testid="guardar-marca" />
        </div>
      </form>
    </Dialog>

    <ConfirmarAccion
      v-model:visible="confirmar"
      :titulo="`¿Desactivar ${porDesactivar?.nombre ?? 'la marca'}?`"
      :mensaje="mensajeDesactivar"
      accion="Desactivar marca"
      @confirmar="porDesactivar && aplicarEstado(porDesactivar, false)"
    />
  </section>
</template>

<style scoped>
.marcas__encabezado {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
  flex-wrap: wrap;
}

.marcas__buscar {
  margin: 1rem 0;
  max-width: 20rem;
}

.marcas__acciones {
  display: flex;
  align-items: center;
  gap: 0.125rem;
}

.marcas__form {
  display: grid;
  gap: 0.5rem;
  min-width: min(24rem, 80vw);
}

.marcas__botones {
  display: flex;
  justify-content: flex-end;
  gap: 0.5rem;
  margin-top: 0.5rem;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}
</style>
