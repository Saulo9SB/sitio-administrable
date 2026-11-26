<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable from 'primevue/datatable'
import Dialog from 'primevue/dialog'
import IconField from 'primevue/iconfield'
import InputIcon from 'primevue/inputicon'
import InputNumber from 'primevue/inputnumber'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Tag from 'primevue/tag'
import ToggleSwitch from 'primevue/toggleswitch'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ConfirmarAccion from '@/components/comunes/ConfirmarAccion.vue'
import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'

/** ADM-019: catálogo de unidades de medida (API-029). */
export interface UnidadMedida {
  id: string
  clave: string
  nombre: string
  abreviatura: string
  nombrePlural: string | null
  claveUnidadSat: string
  aceptaDecimales: boolean
  decimales: number
  cantidadMinima: number
  incremento: number
  activa: boolean
  modificado: { updatedAt: string; updatedBy: string }
}

const unidades = ref<UnidadMedida[]>([])
const busqueda = ref('')
const cargando = ref(true)
const lista = useErroresFormulario()

const filtradas = computed(() => {
  const q = busqueda.value.trim().toLowerCase()
  return q
    ? unidades.value.filter(
        (u) =>
          u.nombre.toLowerCase().includes(q) ||
          u.clave.toLowerCase().includes(q) ||
          u.abreviatura.toLowerCase().includes(q),
      )
    : unidades.value
})

async function cargar() {
  cargando.value = true
  lista.limpiar()
  try {
    unidades.value = await api<UnidadMedida[]>('/unidades-medida')
  } catch (e) {
    lista.capturar(e)
  } finally {
    cargando.value = false
  }
}

onMounted(cargar)

// ---- Alta y edición
const dialogo = ref(false)
const editando = ref<UnidadMedida>()
const clave = ref('')
const nombre = ref('')
const abreviatura = ref('')
const nombrePlural = ref('')
const claveUnidadSat = ref('')
const aceptaDecimales = ref(false)
const decimales = ref(0)
const cantidadMinima = ref(1)
const incremento = ref(1)
const guardando = ref(false)
const form = useErroresFormulario()

function abrir(unidad?: UnidadMedida) {
  editando.value = unidad
  if (unidad) {
    clave.value = unidad.clave
    nombre.value = unidad.nombre
    abreviatura.value = unidad.abreviatura
    nombrePlural.value = unidad.nombrePlural ?? ''
    claveUnidadSat.value = unidad.claveUnidadSat
    aceptaDecimales.value = unidad.aceptaDecimales
    decimales.value = unidad.decimales
    cantidadMinima.value = unidad.cantidadMinima
    incremento.value = unidad.incremento
  } else {
    clave.value = ''
    nombre.value = ''
    abreviatura.value = ''
    nombrePlural.value = ''
    claveUnidadSat.value = ''
    aceptaDecimales.value = false
    decimales.value = 0
    cantidadMinima.value = 1
    incremento.value = 1
  }
  form.limpiar()
  dialogo.value = true
}

/** Decimales que aceptan mínimo e incremento: 0 si la unidad no acepta decimales (API-029). */
const fraccion = computed(() => (aceptaDecimales.value ? decimales.value : 0))

// Sin decimales: Decimales = 0 y mínimo/incremento enteros. Con menos decimales, se redondean.
watch([aceptaDecimales, decimales], () => {
  if (!aceptaDecimales.value) decimales.value = 0
  const f = 10 ** fraccion.value
  cantidadMinima.value = Math.round(cantidadMinima.value * f) / f || 1
  incremento.value = Math.round(incremento.value * f) / f || 1
})

async function guardar() {
  form.limpiar()
  if (!editando.value && !/^[A-Z0-9]{1,10}$/.test(clave.value.trim().toUpperCase()))
    form.fijar('clave', 'Hasta 10 letras mayúsculas o números (ej. PZA).')
  if (!nombre.value.trim()) form.fijar('nombre', 'Es obligatorio.')
  if (!abreviatura.value.trim()) form.fijar('abreviatura', 'Es obligatoria.')
  if (!claveUnidadSat.value.trim()) form.fijar('claveUnidadSat', 'Es obligatoria.')
  if (!(cantidadMinima.value > 0)) form.fijar('cantidadMinima', 'Debe ser mayor que 0.')
  if (!(incremento.value > 0)) form.fijar('incremento', 'Debe ser mayor que 0.')
  if (form.hayErrores.value) return

  guardando.value = true
  try {
    const body = {
      clave: editando.value ? undefined : clave.value.trim().toUpperCase(),
      nombre: nombre.value.trim(),
      abreviatura: abreviatura.value.trim(),
      nombrePlural: nombrePlural.value.trim() || null,
      claveUnidadSat: claveUnidadSat.value.trim().toUpperCase(),
      aceptaDecimales: aceptaDecimales.value,
      decimales: aceptaDecimales.value ? decimales.value : 0,
      cantidadMinima: cantidadMinima.value,
      incremento: incremento.value,
    }
    if (editando.value) await api(`/unidades-medida/${editando.value.id}`, { method: 'PUT', body })
    else await api('/unidades-medida', { method: 'POST', body })
    dialogo.value = false
    await cargar()
  } catch (e) {
    form.capturar(e)
  } finally {
    guardando.value = false
  }
}

// ---- Activar y desactivar. Si la usan productos publicados, la API responde 409 unidad_en_uso
// con un mensaje que explica qué hacer; se muestra arriba de la lista.
const confirmar = ref(false)
const porDesactivar = ref<UnidadMedida>()

function cambiarEstado(unidad: UnidadMedida) {
  if (unidad.activa) {
    porDesactivar.value = unidad
    confirmar.value = true
    return
  }
  void aplicarEstado(unidad, true)
}

async function aplicarEstado(unidad: UnidadMedida, activo: boolean) {
  confirmar.value = false
  try {
    await api(`/unidades-medida/${unidad.id}/estatus`, { method: 'PATCH', body: { activo } })
    await cargar()
  } catch (e) {
    lista.capturar(e)
  }
}

const mensajeDesactivar =
  'Ya no se podrá elegir en productos nuevos. Si algún producto publicado la usa, primero cámbiale la unidad.'
</script>

<template>
  <section class="vista unidades-medida">
    <header class="unidades-medida__encabezado">
      <div>
        <h1>Unidades de medida</h1>
        <p class="texto-secundario">
          Unidades para cantidades de productos (p. ej. pieza, metro, kilogramo). La clave SAT se
          usa en facturación.
        </p>
      </div>
      <Button label="Nueva unidad" icon="pi pi-plus" data-testid="nueva-unidad" @click="abrir()" />
    </header>

    <ResumenErrores
      :errores="[]"
      :general="lista.general.value"
      :reintentar="lista.reintentar.value ? cargar : undefined"
    />

    <IconField class="unidades-medida__buscar">
      <InputIcon class="pi pi-search" />
      <InputText
        v-model="busqueda"
        placeholder="Buscar unidad"
        aria-label="Buscar unidad"
        data-testid="buscar"
      />
    </IconField>

    <p v-if="cargando">Cargando…</p>
    <EstadoVacio
      v-else-if="unidades.length === 0"
      titulo="Aún no hay unidades de medida"
      descripcion="Agrega las unidades que usarás en tus productos (pieza, metro, kilogramo, etc.)."
    />
    <DataTable v-else :value="filtradas" data-key="id" data-testid="tabla-unidades-medida">
      <Column field="clave" header="Clave" style="width: 6rem" />
      <Column field="nombre" header="Nombre" />
      <Column field="abreviatura" header="Abreviatura" style="width: 7rem" />
      <Column field="nombrePlural" header="Plural" />
      <Column field="claveUnidadSat" header="Clave SAT" style="width: 6rem" />
      <Column header="Decimales">
        <template #body="{ data }">
          <span v-if="data.aceptaDecimales">{{ data.decimales }}</span>
          <span v-else class="texto-secundario">No</span>
        </template>
      </Column>
      <Column header="Mínimo">
        <template #body="{ data }">{{ data.cantidadMinima }}</template>
      </Column>
      <Column header="Incremento">
        <template #body="{ data }">{{ data.incremento }}</template>
      </Column>
      <Column header="Estado">
        <template #body="{ data }">
          <Tag
            :value="data.activa ? 'Activa' : 'Inactiva'"
            :severity="data.activa ? 'success' : 'secondary'"
          />
        </template>
      </Column>
      <Column header="Acciones" style="width: 10rem">
        <template #body="{ data }">
          <div class="unidades-medida__acciones">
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
              :data-testid="`estado-${data.clave}`"
              @click="cambiarEstado(data)"
            />
          </div>
        </template>
      </Column>
    </DataTable>

    <Dialog
      v-model:visible="dialogo"
      modal
      :header="editando ? 'Editar unidad de medida' : 'Nueva unidad de medida'"
      class="unidades-medida__dialogo"
    >
      <form class="unidades-medida__form" @submit.prevent="guardar">
        <ResumenErrores
          :errores="form.resumen.value"
          :general="form.general.value"
          :etiquetas="{
            clave: 'Clave',
            nombre: 'Nombre',
            abreviatura: 'Abreviatura',
            nombrePlural: 'Plural',
            claveUnidadSat: 'Clave SAT',
            decimales: 'Decimales',
            cantidadMinima: 'Mínimo',
            incremento: 'Incremento',
          }"
        />
        <label for="campo-clave">Clave <span class="requerido" v-if="!editando">*</span></label>
        <InputText
          id="campo-clave"
          v-model="clave"
          maxlength="10"
          :disabled="!!editando"
          :invalid="!!form.de('clave')"
          data-testid="campo-clave"
          placeholder="Ej. PZA, MTR, KGM"
        />
        <small v-if="form.de('clave')" class="campo__error">{{ form.de('clave') }}</small>
        <Message v-if="!editando" severity="secondary" size="small" variant="simple"
          >Identificador corto en mayúsculas (máx. 10). No se puede cambiar después.</Message
        >

        <label for="campo-nombre">Nombre <span class="requerido">*</span></label>
        <InputText
          id="campo-nombre"
          v-model="nombre"
          maxlength="50"
          :invalid="!!form.de('nombre')"
          data-testid="campo-nombre"
        />
        <small v-if="form.de('nombre')" class="campo__error">{{ form.de('nombre') }}</small>

        <label for="campo-abreviatura">Abreviatura <span class="requerido">*</span></label>
        <InputText
          id="campo-abreviatura"
          v-model="abreviatura"
          maxlength="10"
          :invalid="!!form.de('abreviatura')"
          data-testid="campo-abreviatura"
          placeholder="Ej. pza, m, kg"
        />
        <small v-if="form.de('abreviatura')" class="campo__error">{{
          form.de('abreviatura')
        }}</small>

        <label for="campo-nombre-plural">Plural</label>
        <InputText
          id="campo-nombre-plural"
          v-model="nombrePlural"
          maxlength="50"
          :invalid="!!form.de('nombrePlural')"
          data-testid="campo-nombre-plural"
          placeholder="Ej. piezas, metros, kilogramos"
        />
        <small v-if="form.de('nombrePlural')" class="campo__error">{{
          form.de('nombrePlural')
        }}</small>

        <label for="campo-clave-sat">Clave unidad SAT <span class="requerido">*</span></label>
        <InputText
          id="campo-clave-sat"
          v-model="claveUnidadSat"
          maxlength="3"
          :invalid="!!form.de('claveUnidadSat')"
          data-testid="campo-clave-sat"
          placeholder="Ej. H87"
        />
        <small v-if="form.de('claveUnidadSat')" class="campo__error">{{
          form.de('claveUnidadSat')
        }}</small>
        <Message severity="secondary" size="small" variant="simple"
          >Clave del catálogo SAT (máx. 3 caracteres, mayúsculas). Ej.: H87 (pieza), MTR
          (metro).</Message
        >

        <div class="unidades-medida__fila-switch">
          <label for="campo-acepta-decimales">Acepta decimales</label>
          <ToggleSwitch
            id="campo-acepta-decimales"
            v-model="aceptaDecimales"
            data-testid="campo-acepta-decimales"
          />
        </div>

        <label for="campo-decimales">Decimales</label>
        <InputNumber
          id="campo-decimales"
          v-model="decimales"
          :min="0"
          :max="3"
          :step="1"
          :disabled="!aceptaDecimales"
          :invalid="!!form.de('decimales')"
          data-testid="campo-decimales"
        />
        <small v-if="form.de('decimales')" class="campo__error">{{ form.de('decimales') }}</small>
        <Message v-if="aceptaDecimales" severity="secondary" size="small" variant="simple"
          >De 0 a 3. Mínimo e incremento aceptan esa cantidad de decimales.</Message
        >
        <Message v-else severity="secondary" size="small" variant="simple"
          >Sin decimales: mínimo e incremento son números enteros.</Message
        >

        <label for="campo-cantidad-minima">Cantidad mínima</label>
        <InputNumber
          id="campo-cantidad-minima"
          v-model="cantidadMinima"
          :min="0"
          :min-fraction-digits="0"
          :max-fraction-digits="fraccion"
          :invalid="!!form.de('cantidadMinima')"
          data-testid="campo-cantidad-minima"
        />
        <small v-if="form.de('cantidadMinima')" class="campo__error">{{
          form.de('cantidadMinima')
        }}</small>

        <label for="campo-incremento">Incremento</label>
        <InputNumber
          id="campo-incremento"
          v-model="incremento"
          :min="0"
          :min-fraction-digits="0"
          :max-fraction-digits="fraccion"
          :invalid="!!form.de('incremento')"
          data-testid="campo-incremento"
        />
        <small v-if="form.de('incremento')" class="campo__error">{{ form.de('incremento') }}</small>

        <div class="unidades-medida__botones">
          <Button type="button" label="Volver" severity="secondary" text @click="dialogo = false" />
          <Button type="submit" label="Guardar" :loading="guardando" data-testid="guardar-unidad" />
        </div>
      </form>
    </Dialog>

    <ConfirmarAccion
      v-model:visible="confirmar"
      :titulo="`¿Desactivar ${porDesactivar?.nombre ?? 'la unidad'}?`"
      :mensaje="mensajeDesactivar"
      accion="Desactivar unidad"
      @confirmar="porDesactivar && aplicarEstado(porDesactivar, false)"
    />
  </section>
</template>

<style scoped>
.unidades-medida__encabezado {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
  flex-wrap: wrap;
}

.unidades-medida__buscar {
  margin: 1rem 0;
  max-width: 20rem;
}

.unidades-medida__acciones {
  display: flex;
  align-items: center;
  gap: 0.125rem;
}

.unidades-medida__form {
  display: grid;
  gap: 0.5rem;
  min-width: min(28rem, 85vw);
}

.unidades-medida__fila-switch {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
}

.unidades-medida__botones {
  display: flex;
  justify-content: flex-end;
  gap: 0.5rem;
  margin-top: 0.5rem;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}

.requerido {
  color: var(--p-red-600, #b3261e);
}
</style>
