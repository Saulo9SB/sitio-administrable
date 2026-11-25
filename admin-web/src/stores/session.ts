import { computed, ref } from 'vue'
import { defineStore } from 'pinia'

import { parseDevPermissions, type Permiso } from '@/auth/permissions'

/**
 * Sesión del usuario en la interfaz. Por ahora solo guarda permisos; el login (SEC-001/002)
 * los cargará desde el backend con `setPermisos`. En desarrollo se toman de VITE_DEV_PERMISSIONS.
 */
export const useSessionStore = defineStore('session', () => {
  // Solo en `npm run dev`: sin VITE_DEV_PERMISSIONS se asumen todos; nunca en el build de producción.
  const inicial = import.meta.env.DEV
    ? parseDevPermissions(import.meta.env.VITE_DEV_PERMISSIONS ?? '*')
    : []
  const permisos = ref<Set<Permiso>>(new Set(inicial))

  const lista = computed(() => [...permisos.value])

  function setPermisos(nuevos: readonly Permiso[]) {
    permisos.value = new Set(nuevos)
  }

  function puede(permiso: Permiso | undefined): boolean {
    return permiso === undefined || permisos.value.has(permiso)
  }

  return { permisos: lista, setPermisos, puede }
})
