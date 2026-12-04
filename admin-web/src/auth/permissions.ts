/**
 * Permisos que usa la interfaz para mostrar u ocultar opciones (ADM-001).
 *
 * Convención `<módulo>.<acción>`, la misma del backend (SEC-007, p. ej. `usuarios.ver`).
 * La lista definitiva y su asignación a roles se cierran en SEC-007 / API-007; la interfaz
 * solo oculta opciones: quien autoriza de verdad es el backend (403).
 */
export const Permisos = {
  contenidoVer: 'contenido.ver',
  pedidosVer: 'pedidos.ver',
  pedidosGestionar: 'pedidos.gestionar',
  pedidosMarcarPagado: 'pedidos.marcar_pagado',
  productosVer: 'productos.ver',
  inventarioVer: 'inventario.ver',
  clientesVer: 'clientes.ver',
  configuracionVer: 'configuracion.ver',
  usuariosVer: 'usuarios.ver',
  usuariosEditar: 'usuarios.editar',
  configuracionEditar: 'configuracion.editar',
  auditoriaVer: 'auditoria.ver',
} as const

export type Permiso = (typeof Permisos)[keyof typeof Permisos]

export const TODOS_LOS_PERMISOS: readonly Permiso[] = Object.values(Permisos)

/**
 * Lee la lista de permisos de desarrollo (`VITE_DEV_PERMISSIONS`): `*` = todos,
 * o una lista separada por comas. Solo se usa mientras no exista el login (SEC-001/SEC-002).
 */
export function parseDevPermissions(value: string | undefined): Permiso[] {
  if (!value) return []
  if (value.trim() === '*') return [...TODOS_LOS_PERMISOS]
  const conocidos = new Set<string>(TODOS_LOS_PERMISOS)
  return value
    .split(',')
    .map((p) => p.trim())
    .filter((p): p is Permiso => conocidos.has(p))
}
