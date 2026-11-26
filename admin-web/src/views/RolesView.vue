<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'

import { api, ApiError } from '@/api/http'
import { mensajeDe } from '@/api/mensajes'

/**
 * ADM-008: roles y su matriz de permisos, agrupados por módulo. El Administrador es de fábrica:
 * se ve en solo lectura. Guardar sin cambios no llama a la API. Cambiar permisos cierra las
 * sesiones de los usuarios del rol (SEC-010), y se avisa.
 */
interface Rol {
  id: string
  nombre: string
  esSistema: boolean
  permisos: string[]
  usuarios: number
}
interface Permiso {
  clave: string
  descripcion: string
}

const roles = ref<Rol[]>([])
const permisos = ref<Permiso[]>([])
const seleccionado = ref<Rol>()
const marcados = ref<string[]>([])
const mensaje = ref('')
const error = ref('')
const nuevoNombre = ref('')

const modulos = computed(() => {
  const grupos = new Map<string, Permiso[]>()
  for (const p of permisos.value) {
    const modulo = p.clave.split('.')[0]!
    grupos.set(modulo, [...(grupos.get(modulo) ?? []), p])
  }
  return [...grupos.entries()]
})

const cambios = computed(() => {
  const antes = new Set(seleccionado.value?.permisos ?? [])
  return marcados.value.length !== antes.size || marcados.value.some((p) => !antes.has(p))
})

async function cargar() {
  roles.value = await api<Rol[]>('/roles')
  if (seleccionado.value)
    elegir(roles.value.find((r) => r.id === seleccionado.value!.id) ?? roles.value[0]!)
}

onMounted(async () => {
  permisos.value = await api<Permiso[]>('/permisos')
  await cargar()
  if (roles.value[0] && !seleccionado.value) elegir(roles.value[0])
})

function elegir(rol: Rol) {
  seleccionado.value = rol
  marcados.value = [...rol.permisos]
  mensaje.value = ''
  error.value = ''
}

async function guardar() {
  const rol = seleccionado.value
  if (!rol || rol.esSistema || !cambios.value) return
  try {
    await api(`/roles/${rol.id}/permissions`, { method: 'PUT', body: { permisos: marcados.value } })
    mensaje.value =
      rol.usuarios > 0
        ? `Guardado. Los ${rol.usuarios} usuarios con este rol deberán volver a iniciar sesión.`
        : 'Guardado.'
    await cargar()
  } catch (e) {
    error.value = e instanceof ApiError ? mensajeDe(e.code, e.message) : 'No se pudo guardar.'
  }
}

async function crear() {
  if (!nuevoNombre.value.trim()) return
  try {
    const rol = await api<Rol>('/roles', {
      method: 'POST',
      body: { nombre: nuevoNombre.value, permisos: [] },
    })
    nuevoNombre.value = ''
    await cargar()
    elegir(roles.value.find((r) => r.id === rol.id)!)
  } catch (e) {
    error.value = e instanceof ApiError ? mensajeDe(e.code, e.message) : 'No se pudo crear.'
  }
}
</script>

<template>
  <section class="vista roles">
    <h1>Roles y permisos</h1>
    <Message v-if="error" severity="error" role="alert">{{ error }}</Message>
    <Message v-if="mensaje" severity="success" data-testid="mensaje-roles">{{ mensaje }}</Message>

    <div class="roles__cuerpo">
      <aside class="roles__lista">
        <Button
          v-for="rol in roles"
          :key="rol.id"
          :label="`${rol.nombre} (${rol.usuarios})`"
          :severity="seleccionado?.id === rol.id ? undefined : 'secondary'"
          text
          :data-testid="`rol-${rol.nombre}`"
          @click="elegir(rol)"
        />
        <form class="roles__nuevo" @submit.prevent="crear">
          <InputText
            v-model="nuevoNombre"
            placeholder="Nuevo rol"
            aria-label="Nombre del nuevo rol"
          />
          <Button type="submit" icon="pi pi-plus" aria-label="Crear rol" />
        </form>
      </aside>

      <div v-if="seleccionado" class="roles__matriz">
        <Message v-if="seleccionado.esSistema" severity="info" data-testid="solo-lectura">
          El Administrador viene de fábrica: tiene todos los permisos y no se puede modificar.
        </Message>
        <fieldset v-for="[modulo, lista] in modulos" :key="modulo" class="modulo">
          <legend>{{ modulo }}</legend>
          <label v-for="p in lista" :key="p.clave" class="permiso">
            <Checkbox
              v-model="marcados"
              :value="p.clave"
              :disabled="seleccionado.esSistema"
              :input-id="`p-${p.clave}`"
              :data-testid="`p-${p.clave}`"
            />
            {{ p.descripcion }}
          </label>
        </fieldset>
        <Button
          v-if="!seleccionado.esSistema"
          label="Guardar permisos"
          :disabled="!cambios"
          data-testid="guardar-permisos"
          @click="guardar"
        />
      </div>
    </div>
  </section>
</template>

<style scoped>
.roles__cuerpo {
  display: grid;
  grid-template-columns: minmax(12rem, 16rem) 1fr;
  gap: 1.5rem;
}

@media (max-width: 767px) {
  .roles__cuerpo {
    grid-template-columns: 1fr;
  }
}

.roles__lista {
  display: grid;
  align-content: start;
  gap: 0.25rem;
}

.roles__nuevo {
  display: flex;
  gap: 0.25rem;
  margin-top: 0.5rem;
}

.modulo {
  border: 1px solid var(--p-content-border-color);
  border-radius: 0.5rem;
  margin-bottom: 0.75rem;
}

.permiso {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  min-height: 2rem;
}
</style>
