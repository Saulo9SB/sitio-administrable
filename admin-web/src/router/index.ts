import {
  createRouter,
  createWebHistory,
  type RouteLocationNormalized,
  type RouteLocationRaw,
  type RouteRecordRaw,
  type RouterHistory,
} from 'vue-router'

import { Permisos, type Permiso } from '@/auth/permissions'
import { MENU } from '@/navigation/menu'
import { useSessionStore } from '@/stores/session'
import HomeView from '../views/HomeView.vue'

declare module 'vue-router' {
  interface RouteMeta {
    /** Permiso necesario para entrar; sin él la ruta redirige a /403. */
    permiso?: Permiso
    titulo?: string
    /** No exige sesión (login). */
    publica?: boolean
    /** Se muestra sin el menú lateral (login y cambio de contraseña). */
    sinLayout?: boolean
  }
}

/** Pantallas ya construidas, por nombre de ruta del menú. */
const VISTAS: Record<string, () => Promise<unknown>> = {
  identidad: () => import('../views/IdentidadView.vue'), // ADM-039, ADM-041
  'contenido-inicio': () => import('../views/HomeContenidoView.vue'), // ADM-014
  'contenido-secciones': () => import('../views/SeccionesView.vue'), // ADM-015, ADM-016, ADM-017
  'contenido-footer': () => import('../views/FooterContenidoView.vue'), // ADM-018
  marcas: () => import('../views/MarcasView.vue'), // ADM-042
  'unidades-medida': () => import('../views/UnidadesMedidaView.vue'), // ADM-019
  clientes: () => import('../views/ClientesView.vue'), // ADM-036
  'zonas-entrega': () => import('../views/ZonasEntregaView.vue'), // ADM-029
  pedidos: () => import('../views/PedidosView.vue'), // ADM-030
  productos: () => import('../views/ProductosView.vue'), // ADM-022 (la lista llega con ADM-021)
  usuarios: () => import('../views/UsuariosView.vue'), // ADM-007
  roles: () => import('../views/RolesView.vue'), // ADM-008
  empresa: () => import('../views/EmpresaView.vue'), // ADM-009
  auditoria: () => import('../views/AuditoriaView.vue'), // ADM-012
  'tienda-config': () => import('../views/TiendaView.vue'), // ADM-028
  'tipos-venta': () => import('../views/TiposVentaView.vue'), // ADM-038
  inventario: () => import('../views/InventarioView.vue'), // ADM-026
  mfa: () => import('../views/MfaView.vue'), // ADM-004 (D-56: opcional, en "Mi cuenta")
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
  {
    path: '/login',
    name: 'login',
    component: () => import('../views/LoginView.vue'),
    meta: { titulo: 'Iniciar sesión', publica: true, sinLayout: true },
  },
  {
    path: '/cambiar-contrasena',
    name: 'cambiar-contrasena',
    component: () => import('../views/CambiarContrasenaView.vue'),
    meta: { titulo: 'Cambiar contraseña', sinLayout: true },
  },
  ...rutasDelMenu,
  {
    // Formulario completo del producto (ADM-023) con su galería (ADM-024).
    path: '/productos/:id',
    name: 'producto',
    component: () => import('../views/ProductoView.vue'),
    meta: { permiso: Permisos.productosVer, titulo: 'Producto' },
  },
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

/**
 * Guard de sesión (ADM-003): sin sesión → /login (recordando a dónde iba); con contraseña temporal,
 * solo la pantalla de cambio. La primera vez consulta /auth/me.
 */
export async function sesionGuard(to: RouteLocationNormalized): Promise<true | RouteLocationRaw> {
  const session = useSessionStore()
  if (to.meta.publica) return true
  if ((await session.cargar()) !== 'autenticado') {
    return { name: 'login', query: to.fullPath === '/' ? {} : { desde: to.fullPath } }
  }
  if (session.usuario?.debeCambiarContrasena && to.name !== 'cambiar-contrasena') {
    return { name: 'cambiar-contrasena' }
  }
  return true
}

export function crearRouter(history: RouterHistory = createWebHistory(import.meta.env.BASE_URL)) {
  const router = createRouter({ history, routes })
  router.beforeEach(sesionGuard)
  router.beforeEach((to) => permisoGuard(to, useSessionStore().puede))
  router.afterEach((to) => {
    document.title = to.meta.titulo ? `${to.meta.titulo} · Administración` : 'Administración'
  })
  return router
}

export default crearRouter()
