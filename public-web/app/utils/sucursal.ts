/** PUB-016: sucursal en la que compra el cliente (define el disponible del catálogo). */
export interface SucursalOpcion {
  id: string
  abreviatura: string
  nombre: string
  direccion?: string | null
}

export const CLAVE_SUCURSAL = 'sitio.sucursal'

export interface Resolucion {
  sucursal: SucursalOpcion | null
  /** Hay que preguntarle al cliente antes de mostrar el catálogo. */
  pedir: boolean
}

/**
 * Con una sola sucursal activa se usa sin preguntar. Con varias, vale la guardada solo si sigue
 * activa; si ya no está (o no hay), se vuelve a pedir. Sin sucursales no hay nada que elegir.
 */
export function resolverSucursal(lista: SucursalOpcion[], guardada: string | null): Resolucion {
  if (lista.length === 0) return { sucursal: null, pedir: false }
  if (lista.length === 1) return { sucursal: lista[0]!, pedir: false }
  const previa = guardada ? lista.find((s) => s.id === guardada) : undefined
  return previa ? { sucursal: previa, pedir: false } : { sucursal: null, pedir: true }
}

type Almacen = Pick<Storage, 'getItem' | 'setItem' | 'removeItem'>

const almacenLocal = (): Almacen | null => {
  try {
    return globalThis.localStorage ?? null
  } catch {
    return null
  }
}

/** Lee la sucursal guardada; en modo privado o sin almacenamiento devuelve null. */
export function leerSucursalGuardada(almacen: Almacen | null = almacenLocal()): string | null {
  try {
    return almacen?.getItem(CLAVE_SUCURSAL) ?? null
  } catch {
    return null
  }
}

export function guardarSucursal(id: string | null, almacen: Almacen | null = almacenLocal()) {
  try {
    if (id) almacen?.setItem(CLAVE_SUCURSAL, id)
    else almacen?.removeItem(CLAVE_SUCURSAL)
  } catch {
    // Sin almacenamiento: la elección dura lo que la visita.
  }
}
