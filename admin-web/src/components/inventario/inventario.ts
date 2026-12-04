/** ADM-026: tipos y reglas de pantalla del inventario por almacén (API-041 a API-043). */

export interface Existencia {
  productoId: string
  productoNombre: string
  sku: string
  almacenId: string
  almacenCodigo: string
  almacenNombre: string
  sucursalId: string
  stock: number
  reservado: number
  disponible: number
  minimo: number
  bajoMinimo: boolean
}

export interface AlmacenOpcion {
  id: string
  etiqueta: string
}

export interface UnidadMedida {
  id: string
  clave: string
  decimales: number
  incremento: number
}

export interface SucursalConAlmacenes {
  abreviatura: string
  nombre: string
  activa: boolean
  almacenes: { id: string; codigo: string; nombre: string; activo: boolean }[]
}

export type TipoMovimiento = 'entrada' | 'ajuste'

/** Almacenes activos de sucursales activas, como opciones "CENTRO · A01 Principal". */
export function almacenesDe(sucursales: SucursalConAlmacenes[]): AlmacenOpcion[] {
  return sucursales
    .filter((s) => s.activa)
    .flatMap((s) =>
      s.almacenes
        .filter((a) => a.activo)
        .map((a) => ({ id: a.id, etiqueta: `${s.abreviatura} · ${a.codigo} ${a.nombre}` })),
    )
}

/**
 * Paso del stepper según la unidad: su incremento si lo tiene, si no 1 / 10^decimales
 * (PZA → 1, KG con 3 decimales → 0.001). Sin unidad, piezas enteras.
 */
export function pasoDe(unidad: UnidadMedida | undefined): number {
  if (!unidad) return 1
  if (unidad.incremento > 0) return unidad.incremento
  return 1 / 10 ** unidad.decimales
}

/** ¿La cantidad tiene más decimales de los que permite la unidad? */
export function excedeDecimales(cantidad: number, decimales: number): boolean {
  const factor = 10 ** decimales
  return Math.abs(Math.round(cantidad * factor) - cantidad * factor) > 1e-6
}

/** El ajuste más negativo posible: el físico no puede quedar bajo lo apartado ni en negativo. */
export function ajusteMinimo(e: Pick<Existencia, 'stock' | 'reservado'>): number {
  return Math.max(e.reservado, 0) - e.stock
}

/**
 * Explica por qué un ajuste no procede, con los números del almacén, o `undefined` si procede.
 * Es la misma regla que aplica la BD (`ck_movimiento_disponible`).
 */
export function explicarAjuste(
  e: Pick<Existencia, 'stock' | 'reservado'> | undefined,
  cantidad: number,
): string | undefined {
  if (!e || e.stock + cantidad >= Math.max(e.reservado, 0)) return undefined
  const minimo = ajusteMinimo(e)
  const apartado =
    e.reservado > 0
      ? `hay ${numero(e.reservado)} apartado${e.reservado === 1 ? '' : 's'} para pedidos`
      : 'no puede quedar en negativo'
  return `El físico es ${numero(e.stock)} y ${apartado}: lo más que puedes restar es ${numero(-minimo)}.`
}

export function numero(n: number): string {
  return n.toLocaleString('es-MX', { maximumFractionDigits: 3 })
}
