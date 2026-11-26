import { computed, ref } from 'vue'
import { defineStore } from 'pinia'

import { api, ApiError } from '@/api/http'
import { parseDevPermissions, TODOS_LOS_PERMISOS, type Permiso } from '@/auth/permissions'

/** Respuesta de la API para la sesión (`/auth/login`, `/auth/me`, `/auth/change-password`). */
export interface Sesion {
  id: string
  nombre: string
  correo: string
  rol: string
  esAdministrador: boolean
  sucursalId: string | null
  /** Nombre de la sucursal del usuario (null para el Administrador, que ve todas). */
  sucursalNombre: string | null
  debeCambiarContrasena: boolean
  mfaHabilitado: boolean
  permisos: string[]
}

export type EstadoSesion = 'desconocido' | 'autenticado' | 'anonimo'

/** Respuesta de login cuando falta el segundo factor (SEC-005). */
export class MfaRequerido extends Error {}

/**
 * Sesión del usuario (ADM-003). La API es la autoridad: el admin solo guarda lo que respondió
 * `/auth/me` para mostrar u ocultar opciones.
 *
 * Modo sin login: si `VITE_DEV_PERMISSIONS` está definido en `npm run dev` (lo usan las pruebas de
 * navegador), la sesión se da por iniciada con esos permisos y no se llama a la API.
 */
export const useSessionStore = defineStore('session', () => {
  const permisos = ref<Set<Permiso>>(new Set())
  const usuario = ref<Sesion | null>(null)
  const estado = ref<EstadoSesion>('desconocido')

  const permisosDev = import.meta.env.DEV ? import.meta.env.VITE_DEV_PERMISSIONS : undefined
  if (permisosDev !== undefined) {
    setPermisos(parseDevPermissions(permisosDev))
  }

  const lista = computed(() => [...permisos.value])

  /** Fija los permisos y da la sesión por iniciada (modo sin login y pruebas). */
  function setPermisos(nuevos: readonly Permiso[]) {
    permisos.value = new Set(nuevos)
    estado.value = 'autenticado'
  }

  function puede(permiso: Permiso | undefined): boolean {
    return permiso === undefined || permisos.value.has(permiso)
  }

  function aplicar(sesion: Sesion) {
    usuario.value = sesion
    const conocidos = new Set<string>(TODOS_LOS_PERMISOS)
    setPermisos(sesion.permisos.filter((p): p is Permiso => conocidos.has(p)))
  }

  function marcarAnonimo() {
    usuario.value = null
    permisos.value = new Set()
    estado.value = 'anonimo'
  }

  /** Lee la sesión de la API (una vez); sin sesión o sin conexión queda anónima. */
  async function cargar(): Promise<EstadoSesion> {
    if (estado.value !== 'desconocido') return estado.value
    try {
      aplicar(await api<Sesion>('/auth/me'))
    } catch {
      marcarAnonimo()
    }
    return estado.value
  }

  async function entrar(correo: string, contrasena: string, codigo?: string): Promise<Sesion> {
    try {
      const sesion = await api<Sesion>('/auth/login', {
        method: 'POST',
        body: { correo, contrasena, codigo },
      })
      aplicar(sesion)
      return sesion
    } catch (e) {
      if (e instanceof ApiError && e.code === 'mfa_requerido') throw new MfaRequerido(e.message)
      throw e
    }
  }

  async function cambiarContrasena(actual: string, nueva: string): Promise<void> {
    aplicar(await api<Sesion>('/auth/change-password', { method: 'POST', body: { actual, nueva } }))
  }

  async function salir(): Promise<void> {
    try {
      await api('/auth/logout', { method: 'POST' })
    } finally {
      marcarAnonimo()
    }
  }

  return {
    permisos: lista,
    usuario,
    estado,
    setPermisos,
    puede,
    cargar,
    entrar,
    cambiarContrasena,
    salir,
    marcarAnonimo,
  }
})
