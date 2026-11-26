import {
  createRouter,
  createWebHistory,
  type RouteLocationNormalized,
  type RouteLocationRaw,
  type RouteRecordRaw,
  type RouterHistory,
} from 'vue-router'

import type { Permiso } from '@/auth/permissions'
import { MENU } from '@/navigation/menu'
import { useSessionStore } from '@/stores/session'
import HomeView from '../views/HomeView.vue'

declare module 'vue-router' {
  interface RouteMeta {
    /** Permiso necesario para entrar; sin él la ruta redirige a /403. */
    permiso?: Permiso
    titulo?: string
  }
}

/** Pantallas ya construidas, por nombre de ruta del menú. */
const VISTAS: Record<string, () => Promise<unknown>> = {
  identidad: () => import('../views/IdentidadView.vue'), // ADM-039
  marcas: () => import('../views/MarcasView.vue'), // ADM-042
}

/** Pantallas del menú; las que aún no existen muestran un aviso hasta su tarea ADM-xxx. */
const rutasDelMenu: RouteRecordRaw[] = MENU.flatMap((s) => s.items)
  .filter((item) => item.ruta !== 'home')
  .map((item) => ({
    path: item.path,
    name: item.ruta,
    component: VISTAS[item.ruta] ?? (() => import('../views/ProximamenteView.vue')),
    meta: { permiso: item.permiso, titulo: item.etiqueta },
  }))

export const routes: RouteRecordRaw[] = [
  { path: '/', name: 'home', component: HomeView, meta: { titulo: 'Inicio' } },
  ...rutasDelMenu,
  // Catálogo de componentes comunes (ADM-006): solo en desarrollo, no se publica.
  ...(import.meta.env.DEV
    ? [
        {
          path: '/componentes',
          name: 'componentes',
          component: () => import('../views/ComponentesView.vue'),
          meta: { titulo: 'Componentes' },
        },
      ]
    : []),
  {
    path: '/403',
    name: 'forbidden',
    component: () => import('../views/ForbiddenView.vue'),
    meta: { titulo: 'Sin permiso' },
  },
  {
    path: '/:pathMatch(.*)*',
    name: 'not-found',
    component: () => import('../views/NotFoundView.vue'),
    meta: { titulo: 'No encontrado' },
  },
]

/** Guard de permisos: una ruta con `meta.permiso` que el usuario no tiene redirige a /403. */
export function permisoGuard(
  to: RouteLocationNormalized,
  puede: (permiso: Permiso | undefined) => boolean,
): true | RouteLocationRaw {
  if (puede(to.meta.permiso)) return true
  return { name: 'forbidden', query: { desde: to.fullPath } }
}

export function crearRouter(history: RouterHistory = createWebHistory(import.meta.env.BASE_URL)) {
  const router = createRouter({ history, routes })
  router.beforeEach((to) => permisoGuard(to, useSessionStore().puede))
  router.afterEach((to) => {
    document.title = to.meta.titulo ? `${to.meta.titulo} · Administración` : 'Administración'
  })
  return router
}

export default crearRouter()
