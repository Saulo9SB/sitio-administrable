/** ADM-010: tipos y reglas de pantalla de sucursales y almacenes (API-012, API-013, API-014). */

export interface Almacen {
  id: string
  codigo: string
  nombre: string
  esPrincipal: boolean
  activo: boolean
}

export interface Sucursal {
  id: string
  empresaId: string
  abreviatura: string
  nombre: string
  direccion: string | null
  telefono: string | null
  horario: string | null
  mapaUrl: string | null
  codigoPostal: string | null
  encargadoId: string | null
  activa: boolean
  almacenes: Almacen[]
  modificado: { updatedAt: string; updatedBy: string }
}

export interface DatosSucursal {
  abreviatura: string
  nombre: string
  direccion: string
  telefono: string
  horario: string
  mapaUrl: string
  codigoPostal: string
}

export interface PedidoPendiente {
  id: string
  folio: string
  estadoPago: string
  estadoEntrega: string
}

export interface DependenciasSucursal {
  almacenes: { id: string; codigo: string; nombre: string }[]
  pedidosPendientes: PedidoPendiente[]
  usuarios: { id: string; nombre: string; correo: string | null }[]
}

export const SUCURSAL_VACIA: DatosSucursal = {
  abreviatura: '',
  nombre: '',
  direccion: '',
  telefono: '',
  horario: '',
  mapaUrl: '',
  codigoPostal: '',
}

export function datosDe(s: Sucursal): DatosSucursal {
  return {
    abreviatura: s.abreviatura,
    nombre: s.nombre,
    direccion: s.direccion ?? '',
    telefono: s.telefono ?? '',
    horario: s.horario ?? '',
    mapaUrl: s.mapaUrl ?? '',
    codigoPostal: s.codigoPostal ?? '',
  }
}

/** Cuerpo para POST/PUT: los opcionales vacíos van como null; el encargado aún no se asigna (D-24). */
export function cuerpoSucursal(d: DatosSucursal) {
  const opcional = (v: string) => v.trim() || null
  return {
    abreviatura: d.abreviatura.trim().toUpperCase(),
    nombre: d.nombre.trim(),
    direccion: opcional(d.direccion),
    telefono: opcional(d.telefono),
    horario: opcional(d.horario),
    mapaUrl: opcional(d.mapaUrl),
    codigoPostal: opcional(d.codigoPostal),
    encargadoId: null,
  }
}

/**
 * Acciones permitidas sobre un almacén. El A01 (principal) no se desactiva mientras la sucursal
 * esté activa (DB-015); en una sucursal inactiva no se agregan ni activan almacenes.
 */
export function accionesAlmacen(a: Almacen, sucursalActiva: boolean) {
  return {
    renombrar: true,
    desactivar: a.activo && !(a.esPrincipal && sucursalActiva),
    activar: !a.activo && sucursalActiva,
  }
}

/** Pedidos pendientes que trae un 409 `sucursal_con_pedidos_pendientes` (extensión `pedidos`). */
export function pedidosDelConflicto(
  cuerpo: Record<string, unknown> | undefined,
): PedidoPendiente[] {
  const pedidos = cuerpo?.pedidos
  return Array.isArray(pedidos) ? (pedidos as PedidoPendiente[]) : []
}
