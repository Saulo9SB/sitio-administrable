<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable from 'primevue/datatable'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Tag from 'primevue/tag'
import Textarea from 'primevue/textarea'

import { api, ApiError } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import {
  accionesAlmacen,
  cuerpoSucursal,
  datosDe,
  pedidosDelConflicto,
  SUCURSAL_VACIA,
  type Almacen,
  type DatosSucursal,
  type DependenciasSucursal,
  type PedidoPendiente,
  type Sucursal,
} from './sucursales'

/**
 * ADM-010: sucursales de la empresa y sus almacenes. El A01 lleva la etiqueta "Principal" y no
 * ofrece desactivarse mientras la sucursal esté activa. Desactivar una sucursal primero muestra lo
 * que depende de ella (almacenes, pedidos pendientes, usuarios) y pide un motivo; si la API
 * responde 409 por pedidos pendientes, se muestra la lista que devuelve.
 */
const props = defineProps<{ empresaId: string }>()

const sucursales = ref<Sucursal[]>([])
const cargando = ref(false)
const aviso = ref('')

async function cargar() {
  cargando.value = true
  try {
    sucursales.value = await api<Sucursal[]>(`/empresas/${props.empresaId}/sucursales`)
    if (seleccionada.value)
      seleccionada.value = sucursales.value.find((s) => s.id === seleccionada.value!.id)
  } finally {
    cargando.value = false
  }
}
onMounted(cargar)
watch(() => props.empresaId, cargar)

// ---------- Alta y edición de sucursal ----------
const formSucursal = useErroresFormulario()
const editor = ref(false)
const editando = ref<Sucursal>()
const datos = ref<DatosSucursal>({ ...SUCURSAL_VACIA })
const guardando = ref(false)

function nueva() {
  editando.value = undefined
  datos.value = { ...SUCURSAL_VACIA }
  formSucursal.limpiar()
  editor.value = true
}

function editar(s: Sucursal) {
  editando.value = s
  datos.value = datosDe(s)
  formSucursal.limpiar()
  editor.value = true
}

watch(
  () => datos.value.abreviatura,
  (v) => (datos.value.abreviatura = v.toUpperCase()),
)

async function guardarSucursal() {
  formSucursal.limpiar()
  guardando.value = true
  try {
    const body = cuerpoSucursal(datos.value)
    if (editando.value) {
      await api(`/sucursales/${editando.value.id}`, { method: 'PUT', body })
      aviso.value = `Sucursal ${body.nombre} guardada.`
    } else {
      await api(`/empresas/${props.empresaId}/sucursales`, { method: 'POST', body })
      aviso.value = `Sucursal ${body.nombre} creada con su almacén principal A01.`
    }
    editor.value = false
    await cargar()
  } catch (e) {
    formSucursal.capturar(e)
  } finally {
    guardando.value = false
  }
}

// ---------- Desactivar / activar sucursal ----------
const baja = ref<Sucursal>()
const dependencias = ref<DependenciasSucursal>()
const motivo = ref('')
const pedidosBloqueo = ref<PedidoPendiente[]>([])
const formBaja = useErroresFormulario()
const procesandoBaja = ref(false)
const dialogoBaja = computed({
  get: () => !!baja.value,
  set: (v) => {
    if (!v) baja.value = undefined
  },
})
const pedidosPendientes = computed(() =>
  pedidosBloqueo.value.length
    ? pedidosBloqueo.value
    : (dependencias.value?.pedidosPendientes ?? []),
)

async function pedirBaja(s: Sucursal) {
  formBaja.limpiar()
  motivo.value = ''
  pedidosBloqueo.value = []
  dependencias.value = undefined
  try {
    dependencias.value = await api<DependenciasSucursal>(`/sucursales/${s.id}/desactivar`, {
      method: 'POST',
      body: { confirmar: false, motivo: null },
    })
    baja.value = s
  } catch (e) {
    aviso.value = ''
    formSucursal.capturar(e)
  }
}

async function confirmarBaja() {
  if (!baja.value) return
  formBaja.limpiar()
  if (!motivo.value.trim()) {
    formBaja.fijar('motivo', 'Escribe por qué se desactiva la sucursal.')
    return
  }
  procesandoBaja.value = true
  try {
    const nombre = baja.value.nombre
    await api(`/sucursales/${baja.value.id}/desactivar`, {
      method: 'POST',
      body: { confirmar: true, motivo: motivo.value.trim() },
    })
    baja.value = undefined
    aviso.value = `Sucursal ${nombre} desactivada: ya no aparece en el sitio ni recibe pedidos.`
    await cargar()
  } catch (e) {
    if (e instanceof ApiError && e.code === 'sucursal_con_pedidos_pendientes') {
      pedidosBloqueo.value = pedidosDelConflicto(e.cuerpo)
      formBaja.general.value = e.message
    } else {
      formBaja.capturar(e)
    }
  } finally {
    procesandoBaja.value = false
  }
}

async function activar(s: Sucursal) {
  formSucursal.limpiar()
  try {
    await api(`/sucursales/${s.id}/activar`, { method: 'POST' })
    aviso.value = `Sucursal ${s.nombre} activada junto con su almacén principal.`
    await cargar()
  } catch (e) {
    formSucursal.capturar(e)
  }
}

// ---------- Almacenes de la sucursal seleccionada ----------
const seleccionada = ref<Sucursal>()
const formAlmacen = useErroresFormulario()
const nuevoAlmacen = ref({ codigo: '', nombre: '' })
const renombrando = ref<Almacen>()
const nombreAlmacen = ref('')

function verAlmacenes(s: Sucursal) {
  seleccionada.value = s
  formAlmacen.limpiar()
  renombrando.value = undefined
  nuevoAlmacen.value = { codigo: '', nombre: '' }
}

watch(
  () => nuevoAlmacen.value.codigo,
  (v) => (nuevoAlmacen.value.codigo = v.toUpperCase()),
)

async function accionAlmacen(trabajo: () => Promise<unknown>, mensaje: string) {
  formAlmacen.limpiar()
  try {
    await trabajo()
    aviso.value = mensaje
    await cargar()
    return true
  } catch (e) {
    formAlmacen.capturar(e)
    return false
  }
}

async function agregarAlmacen() {
  const s = seleccionada.value
  if (!s) return
  const body = {
    codigo: nuevoAlmacen.value.codigo.trim(),
    nombre: nuevoAlmacen.value.nombre.trim(),
  }
  const ok = await accionAlmacen(
    () => api(`/sucursales/${s.id}/almacenes`, { method: 'POST', body }),
    `Almacén ${body.codigo} agregado a ${s.nombre}.`,
  )
  if (ok) nuevoAlmacen.value = { codigo: '', nombre: '' }
}

function empezarRenombrar(a: Almacen) {
  renombrando.value = a
  nombreAlmacen.value = a.nombre
}

async function guardarNombre() {
  const a = renombrando.value
  if (!a) return
  const ok = await accionAlmacen(
    () =>
      api(`/almacenes/${a.id}`, { method: 'PUT', body: { nombre: nombreAlmacen.value.trim() } }),
    `Almacén ${a.codigo} renombrado.`,
  )
  if (ok) renombrando.value = undefined
}

function cambiarEstadoAlmacen(a: Almacen, activo: boolean) {
  return accionAlmacen(
    () => api(`/almacenes/${a.id}/${activo ? 'activar' : 'desactivar'}`, { method: 'POST' }),
    `Almacén ${a.codigo} ${activo ? 'activado' : 'desactivado'}.`,
  )
}

const etiquetas = {
  abreviatura: 'Abreviatura',
  nombre: 'Nombre',
  direccion: 'Dirección',
  telefono: 'Teléfono',
  horario: 'Horario',
  mapaUrl: 'Liga del mapa',
  codigoPostal: 'Código postal',
  codigo: 'Código',
  motivo: 'Motivo',
}
</script>

<template>
  <section class="sucursales" aria-labelledby="titulo-sucursales">
    <header class="sucursales__encabezado">
      <h2 id="titulo-sucursales">Sucursales</h2>
      <Button
        label="Nueva sucursal"
        icon="pi pi-plus"
        data-testid="nueva-sucursal"
        @click="nueva"
      />
    </header>

    <Message v-if="aviso" severity="success" data-testid="aviso-sucursales">{{ aviso }}</Message>
    <ResumenErrores
      v-if="!editor"
      :errores="formSucursal.resumen.value"
      :general="formSucursal.general.value"
      :etiquetas="etiquetas"
    />

    <DataTable
      :value="sucursales"
      :loading="cargando"
      data-key="id"
      data-testid="tabla-sucursales"
      size="small"
    >
      <template #empty>Aún no hay sucursales. Crea la primera con "Nueva sucursal".</template>
      <Column field="abreviatura" header="Abreviatura" />
      <Column field="nombre" header="Nombre" />
      <Column field="telefono" header="Teléfono" />
      <Column header="Estado">
        <template #body="{ data }">
          <Tag
            :value="data.activa ? 'Activa' : 'Inactiva'"
            :severity="data.activa ? 'success' : 'secondary'"
          />
        </template>
      </Column>
      <Column header="Acciones">
        <template #body="{ data }">
          <div class="acciones">
            <Button
              label="Almacenes"
              size="small"
              text
              :data-testid="`almacenes-${data.abreviatura}`"
              @click="verAlmacenes(data)"
            />
            <Button
              label="Editar"
              size="small"
              text
              :data-testid="`editar-${data.abreviatura}`"
              @click="editar(data)"
            />
            <Button
              v-if="data.activa"
              label="Desactivar"
              size="small"
              text
              severity="danger"
              :data-testid="`desactivar-${data.abreviatura}`"
              @click="pedirBaja(data)"
            />
            <Button
              v-else
              label="Activar"
              size="small"
              text
              :data-testid="`activar-${data.abreviatura}`"
              @click="activar(data)"
            />
          </div>
        </template>
      </Column>
    </DataTable>

    <!-- Almacenes de la sucursal seleccionada -->
    <section
      v-if="seleccionada"
      class="almacenes"
      aria-labelledby="titulo-almacenes"
      data-testid="almacenes"
    >
      <h3 id="titulo-almacenes">Almacenes de {{ seleccionada.nombre }}</h3>
      <ResumenErrores
        :errores="formAlmacen.resumen.value"
        :general="formAlmacen.general.value"
        :etiquetas="etiquetas"
      />
      <ul class="almacenes__lista">
        <li
          v-for="a in seleccionada.almacenes"
          :key="a.id"
          class="almacen"
          :data-testid="`almacen-${a.codigo}`"
        >
          <template v-if="renombrando?.id === a.id">
            <label :for="`nombre-${a.id}`" class="sr-only">Nombre del almacén {{ a.codigo }}</label>
            <InputText :id="`nombre-${a.id}`" v-model="nombreAlmacen" maxlength="80" />
            <Button
              label="Guardar"
              size="small"
              data-testid="guardar-nombre"
              @click="guardarNombre"
            />
            <Button
              label="Volver"
              size="small"
              text
              severity="secondary"
              @click="renombrando = undefined"
            />
          </template>
          <template v-else>
            <strong>{{ a.codigo }}</strong>
            <span>{{ a.nombre }}</span>
            <Tag v-if="a.esPrincipal" value="Principal" severity="info" data-testid="principal" />
            <Tag
              :value="a.activo ? 'Activo' : 'Inactivo'"
              :severity="a.activo ? 'success' : 'secondary'"
            />
            <span class="acciones">
              <Button
                v-if="accionesAlmacen(a, seleccionada.activa).renombrar"
                label="Renombrar"
                size="small"
                text
                :data-testid="`renombrar-${a.codigo}`"
                @click="empezarRenombrar(a)"
              />
              <Button
                v-if="accionesAlmacen(a, seleccionada.activa).desactivar"
                label="Desactivar"
                size="small"
                text
                severity="danger"
                :data-testid="`desactivar-almacen-${a.codigo}`"
                @click="cambiarEstadoAlmacen(a, false)"
              />
              <Button
                v-if="accionesAlmacen(a, seleccionada.activa).activar"
                label="Activar"
                size="small"
                text
                :data-testid="`activar-almacen-${a.codigo}`"
                @click="cambiarEstadoAlmacen(a, true)"
              />
            </span>
          </template>
        </li>
      </ul>

      <form v-if="seleccionada.activa" class="almacenes__alta" @submit.prevent="agregarAlmacen">
        <label for="almacen-codigo">Código</label>
        <InputText
          id="almacen-codigo"
          v-model="nuevoAlmacen.codigo"
          maxlength="10"
          placeholder="A02"
          :invalid="!!formAlmacen.de('codigo')"
          data-testid="almacen-codigo"
        />
        <label for="almacen-nombre">Nombre</label>
        <InputText
          id="almacen-nombre"
          v-model="nuevoAlmacen.nombre"
          maxlength="80"
          :invalid="!!formAlmacen.de('nombre')"
          data-testid="almacen-nombre"
        />
        <Button
          type="submit"
          label="Agregar almacén"
          icon="pi pi-plus"
          data-testid="agregar-almacen"
        />
      </form>
      <p v-else class="texto-secundario">
        La sucursal está inactiva: actívala para agregar o activar almacenes.
      </p>
    </section>

    <!-- Formulario de sucursal -->
    <Dialog
      v-model:visible="editor"
      modal
      :header="editando ? `Editar ${editando.nombre}` : 'Nueva sucursal'"
      :draggable="false"
      :pt="{ root: { 'data-testid': 'dialogo-sucursal' } }"
    >
      <ResumenErrores
        :errores="formSucursal.resumen.value"
        :general="formSucursal.general.value"
        :etiquetas="etiquetas"
      />
      <form id="form-sucursal" class="form" @submit.prevent="guardarSucursal">
        <label for="suc-abreviatura">Abreviatura</label>
        <InputText
          id="suc-abreviatura"
          v-model="datos.abreviatura"
          maxlength="10"
          :invalid="!!formSucursal.de('abreviatura')"
          data-testid="suc-abreviatura"
        />
        <label for="suc-nombre">Nombre</label>
        <InputText
          id="suc-nombre"
          v-model="datos.nombre"
          maxlength="120"
          :invalid="!!formSucursal.de('nombre')"
          data-testid="suc-nombre"
        />
        <label for="suc-direccion">Dirección</label>
        <InputText id="suc-direccion" v-model="datos.direccion" maxlength="250" />
        <label for="suc-telefono">Teléfono (10 dígitos)</label>
        <InputText
          id="suc-telefono"
          v-model="datos.telefono"
          inputmode="tel"
          maxlength="14"
          :invalid="!!formSucursal.de('telefono')"
          data-testid="suc-telefono"
        />
        <label for="suc-horario">Horario</label>
        <InputText id="suc-horario" v-model="datos.horario" maxlength="200" />
        <label for="suc-mapa">Liga del mapa (https)</label>
        <InputText
          id="suc-mapa"
          v-model="datos.mapaUrl"
          inputmode="url"
          :invalid="!!formSucursal.de('mapaUrl')"
        />
        <label for="suc-cp">Código postal</label>
        <InputText
          id="suc-cp"
          v-model="datos.codigoPostal"
          inputmode="numeric"
          maxlength="5"
          :invalid="!!formSucursal.de('codigoPostal')"
        />
      </form>
      <template #footer>
        <Button label="Volver" severity="secondary" text @click="editor = false" />
        <Button
          type="submit"
          form="form-sucursal"
          label="Guardar"
          :loading="guardando"
          data-testid="guardar-sucursal"
        />
      </template>
    </Dialog>

    <!-- Desactivar sucursal: dependencias + motivo -->
    <Dialog
      v-model:visible="dialogoBaja"
      modal
      :header="baja ? `Desactivar ${baja.nombre}` : ''"
      :closable="!procesandoBaja"
      :draggable="false"
      :pt="{ root: { 'data-testid': 'dialogo-baja' } }"
    >
      <p>
        La sucursal dejará de aparecer en el sitio y no recibirá pedidos. Esto es lo que depende de
        ella:
      </p>
      <ResumenErrores
        :errores="formBaja.resumen.value"
        :general="formBaja.general.value"
        :etiquetas="etiquetas"
      />
      <div v-if="dependencias" class="dependencias">
        <h4>Almacenes que se desactivarán ({{ dependencias.almacenes.length }})</h4>
        <ul data-testid="dep-almacenes">
          <li v-for="a in dependencias.almacenes" :key="a.id">{{ a.codigo }} — {{ a.nombre }}</li>
        </ul>
        <h4>Pedidos pendientes ({{ pedidosPendientes.length }})</h4>
        <ul v-if="pedidosPendientes.length" data-testid="dep-pedidos">
          <li v-for="p in pedidosPendientes" :key="p.id">
            {{ p.folio }} · pago {{ p.estadoPago }} · entrega {{ p.estadoEntrega }}
          </li>
        </ul>
        <p v-else class="texto-secundario">Ninguno.</p>
        <Message
          v-if="pedidosPendientes.length"
          severity="warn"
          :closable="false"
          data-testid="aviso-pedidos"
        >
          Entrega o cancela estos pedidos antes de desactivar la sucursal.
        </Message>
        <h4>Usuarios asignados ({{ dependencias.usuarios.length }})</h4>
        <ul v-if="dependencias.usuarios.length" data-testid="dep-usuarios">
          <li v-for="u in dependencias.usuarios" :key="u.id">
            {{ u.nombre }}<template v-if="u.correo"> ({{ u.correo }})</template>
          </li>
        </ul>
        <p v-else class="texto-secundario">Ninguno.</p>
      </div>
      <label for="baja-motivo" class="dependencias__motivo">Motivo</label>
      <Textarea
        id="baja-motivo"
        v-model="motivo"
        rows="3"
        maxlength="200"
        :invalid="!!formBaja.de('motivo')"
        :disabled="procesandoBaja"
        data-testid="baja-motivo"
      />
      <template #footer>
        <Button
          label="Volver"
          severity="secondary"
          text
          :disabled="procesandoBaja"
          @click="dialogoBaja = false"
        />
        <Button
          label="Desactivar sucursal"
          severity="danger"
          :loading="procesandoBaja"
          :disabled="pedidosPendientes.length > 0"
          data-testid="confirmar-baja"
          @click="confirmarBaja"
        />
      </template>
    </Dialog>
  </section>
</template>

<style scoped>
.sucursales {
  margin-top: 2rem;
  display: grid;
  gap: 0.75rem;
}
.sucursales__encabezado {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 1rem;
  flex-wrap: wrap;
}
.acciones {
  display: inline-flex;
  gap: 0.25rem;
  flex-wrap: wrap;
}
.almacenes__lista {
  list-style: none;
  padding: 0;
  margin: 0;
  display: grid;
  gap: 0.5rem;
}
.almacen {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  flex-wrap: wrap;
}
.almacenes__alta {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  flex-wrap: wrap;
}
.form {
  display: grid;
  gap: 0.5rem;
  min-width: min(28rem, 80vw);
}
.dependencias h4 {
  margin: 0.75rem 0 0.25rem;
}
.dependencias__motivo {
  display: block;
  margin-top: 0.75rem;
  font-weight: 600;
}
.sr-only {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip: rect(0 0 0 0);
  white-space: nowrap;
}
</style>
