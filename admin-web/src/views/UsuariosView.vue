<script setup lang="ts">
import { onMounted, ref } from 'vue'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable from 'primevue/datatable'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'
import Tag from 'primevue/tag'

import { api, ApiError } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ConfirmarAccion from '@/components/comunes/ConfirmarAccion.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import { MENSAJES } from '@/api/mensajes'

/** ADM-007: usuarios del admin (API-003/004/005/006). */
export interface UsuarioFila {
  id: string
  nombre: string
  correo: string
  rol: { id: string; nombre: string }
  sucursal: { id: string; nombre: string } | null
  activo: boolean
  mfaHabilitado: boolean
  ultimoAcceso: string | null
}
interface Opcion {
  id: string
  nombre: string
}

const usuarios = ref<UsuarioFila[]>([])
const roles = ref<(Opcion & { esSistema: boolean })[]>([])
const sucursales = ref<Opcion[]>([])
const aviso = ref('')

async function cargar() {
  const pagina = await api<{ items: UsuarioFila[] }>('/users?tamano=200')
  usuarios.value = pagina.items
}

onMounted(async () => {
  try {
    await cargar()
    roles.value = await api('/roles')
    const empresas = await api<{ id: string }[]>('/empresas')
    const listas = await Promise.all(
      empresas.map((e) => api<Opcion[]>(`/empresas/${e.id}/sucursales?activa=true`)),
    )
    sucursales.value = listas.flat()
  } catch (e) {
    aviso.value = e instanceof ApiError ? e.message : 'No se pudo cargar.'
  }
})

// ---- Alta
const dialogo = ref(false)
const form = useErroresFormulario()
const nuevo = ref({ nombre: '', correo: '', rolId: '', sucursalId: '' as string | null })
const temporal = ref('')
const copiado = ref(false)

const esAdmin = (rolId: string) => roles.value.find((r) => r.id === rolId)?.esSistema ?? false

function abrir() {
  nuevo.value = { nombre: '', correo: '', rolId: '', sucursalId: null }
  form.limpiar()
  temporal.value = ''
  dialogo.value = true
}

async function crear() {
  form.limpiar()
  try {
    const body = {
      ...nuevo.value,
      sucursalId: esAdmin(nuevo.value.rolId) ? null : nuevo.value.sucursalId || null,
    }
    const r = await api<{ contrasenaTemporal: string }>('/users', { method: 'POST', body })
    temporal.value = r.contrasenaTemporal
    await cargar()
  } catch (e) {
    if (e instanceof ApiError && e.code && MENSAJES[e.code]) form.general.value = MENSAJES[e.code]!
    else form.capturar(e)
  }
}

async function copiar() {
  await navigator.clipboard?.writeText(temporal.value)
  copiado.value = true
}

// ---- Desactivar (con confirmación) y reactivar
const confirmar = ref(false)
const porDesactivar = ref<UsuarioFila>()

async function cambiarEstado(u: UsuarioFila, activo: boolean) {
  confirmar.value = false
  aviso.value = ''
  try {
    await api(`/users/${u.id}/${activo ? 'activate' : 'deactivate'}`, { method: 'POST', body: {} })
    await cargar()
  } catch (e) {
    aviso.value =
      e instanceof ApiError
        ? (MENSAJES[e.code ?? ''] ?? e.message)
        : 'No se pudo cambiar el estado.'
  }
}

// ---- Restablecer contraseña
const restablecida = ref<{ nombre: string; temporal: string }>()
async function restablecer(u: UsuarioFila) {
  const r = await api<{ contrasenaTemporal: string }>(`/users/${u.id}/reset-password`, {
    method: 'POST',
    body: {},
  })
  restablecida.value = { nombre: u.nombre, temporal: r.contrasenaTemporal }
}
</script>

<template>
  <section class="vista">
    <header class="encabezado">
      <h1>Usuarios</h1>
      <Button label="Nuevo usuario" icon="pi pi-plus" data-testid="nuevo-usuario" @click="abrir" />
    </header>
    <Message v-if="aviso" severity="error" role="alert" data-testid="aviso">{{ aviso }}</Message>
    <Message v-if="restablecida" severity="info" data-testid="restablecida">
      Contraseña temporal de {{ restablecida.nombre }}:
      <code>{{ restablecida.temporal }}</code> (solo se muestra ahora).
    </Message>

    <DataTable :value="usuarios" data-key="id" data-testid="tabla-usuarios">
      <Column field="nombre" header="Nombre" />
      <Column field="correo" header="Correo" />
      <Column header="Rol"
        ><template #body="{ data }">{{ data.rol.nombre }}</template></Column
      >
      <Column header="Sucursal"
        ><template #body="{ data }">{{ data.sucursal?.nombre ?? 'Todas' }}</template></Column
      >
      <Column header="Estado">
        <template #body="{ data }"
          ><Tag
            :value="data.activo ? 'Activo' : 'Inactivo'"
            :severity="data.activo ? 'success' : 'secondary'"
        /></template>
      </Column>
      <Column header="Acciones">
        <template #body="{ data }">
          <Button
            v-if="data.activo"
            label="Desactivar"
            text
            size="small"
            :data-testid="`desactivar-${data.correo}`"
            @click="((porDesactivar = data), (confirmar = true))"
          />
          <Button v-else label="Activar" text size="small" @click="cambiarEstado(data, true)" />
          <Button label="Restablecer contraseña" text size="small" @click="restablecer(data)" />
        </template>
      </Column>
    </DataTable>

    <Dialog v-model:visible="dialogo" modal header="Nuevo usuario">
      <div v-if="temporal" class="form" data-testid="temporal">
        <Message severity="success">Usuario creado.</Message>
        <p>
          Contraseña temporal (se muestra <strong>una sola vez</strong>; al entrar deberá
          cambiarla):
        </p>
        <code class="temporal">{{ temporal }}</code>
        <Button
          :label="copiado ? 'Copiada' : 'Copiar'"
          icon="pi pi-copy"
          severity="secondary"
          data-testid="copiar"
          @click="copiar"
        />
        <Button label="Cerrar" @click="dialogo = false" />
      </div>
      <form v-else class="form" @submit.prevent="crear">
        <ResumenErrores :errores="form.resumen.value" :general="form.general.value" />
        <label for="campo-nombre">Nombre</label>
        <InputText id="campo-nombre" v-model="nuevo.nombre" data-testid="u-nombre" />
        <label for="campo-correo">Correo</label>
        <InputText id="campo-correo" v-model="nuevo.correo" type="email" data-testid="u-correo" />
        <label for="campo-rolId">Rol</label>
        <Select
          v-model="nuevo.rolId"
          input-id="campo-rolId"
          :options="roles"
          option-label="nombre"
          option-value="id"
          placeholder="Elige un rol"
        />
        <template v-if="nuevo.rolId && !esAdmin(nuevo.rolId)">
          <label for="campo-sucursalId">Sucursal</label>
          <Select
            v-model="nuevo.sucursalId"
            input-id="campo-sucursalId"
            :options="sucursales"
            option-label="nombre"
            option-value="id"
            placeholder="Elige la sucursal"
          />
        </template>
        <Button type="submit" label="Crear usuario" data-testid="crear-usuario" />
      </form>
    </Dialog>

    <ConfirmarAccion
      v-model:visible="confirmar"
      :titulo="`¿Desactivar a ${porDesactivar?.nombre ?? ''}?`"
      mensaje="No podrá entrar al admin y su sesión abierta se cerrará de inmediato."
      accion="Desactivar usuario"
      @confirmar="porDesactivar && cambiarEstado(porDesactivar, false)"
    />
  </section>
</template>

<style scoped>
.encabezado {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 1rem;
}

.form {
  display: grid;
  gap: 0.5rem;
  min-width: min(24rem, 80vw);
}

.temporal {
  font-size: 1.25rem;
  letter-spacing: 0.05em;
}
</style>
