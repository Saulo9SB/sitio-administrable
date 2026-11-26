/**
 * PUB-022: carrito del cliente. Funciones puras (cada una devuelve un carrito nuevo) para que el
 * composable solo guarde y persista. El carrito pertenece a una sucursal: los precios son los
 * mismos, pero el disponible no, así que al cambiar de sucursal se vacía (y se avisa).
 */
export interface UnidadLinea {
  abreviatura: string
  decimales: number
  cantidadMinima: number
  incremento: number
}

export interface LineaCarrito {
  slug: string
  nombre: string
  precio: number
  unidad: UnidadLinea
  cantidad: number
  imagen: string | null
}

export interface Carrito {
  sucursalId: string | null
  lineas: LineaCarrito[]
}

export const CLAVE_CARRITO = 'sitio.carrito'
export const CARRITO_VACIO: Carrito = Object.freeze({ sucursalId: null, lineas: [] }) as Carrito

const redondear = (v: number, decimales: number) => Number(v.toFixed(decimales))

/** Agrega una línea; si el producto ya está, suma la cantidad. */
export function agregar(c: Carrito, linea: LineaCarrito): Carrito {
  const previa = c.lineas.find((l) => l.slug === linea.slug)
  if (!previa) return { ...c, lineas: [...c.lineas, { ...linea }] }
  const cantidad = redondear(previa.cantidad + linea.cantidad, linea.unidad.decimales)
  return { ...c, lineas: c.lineas.map((l) => (l.slug === linea.slug ? { ...l, ...linea, cantidad } : l)) }
}

/** Cambia la cantidad de una línea; 0 o menos la quita. */
export function cambiarCantidad(c: Carrito, slug: string, cantidad: number): Carrito {
  if (!(cantidad > 0)) return quitar(c, slug)
  return { ...c, lineas: c.lineas.map((l) => (l.slug === slug ? { ...l, cantidad } : l)) }
}

export function quitar(c: Carrito, slug: string): Carrito {
  return { ...c, lineas: c.lineas.filter((l) => l.slug !== slug) }
}

export function vaciar(c: Carrito): Carrito {
  return { ...c, lineas: [] }
}

/**
 * Ata el carrito a la sucursal elegida. Si tenía productos de otra sucursal, se vacía y
 * `vaciado` indica que hay que avisarle al cliente.
 */
export function paraSucursal(c: Carrito, sucursalId: string | null): { carrito: Carrito; vaciado: boolean } {
  if (c.sucursalId === sucursalId) return { carrito: c, vaciado: false }
  const vaciado = c.sucursalId !== null && c.lineas.length > 0
  return { carrito: { sucursalId, lineas: vaciado ? [] : c.lineas }, vaciado }
}

/** Para el contador del menú: cuántos productos distintos hay. */
export const productosEnCarrito = (c: Carrito) => c.lineas.length

export const subtotal = (c: Carrito) =>
  Math.round(c.lineas.reduce((s, l) => s + l.precio * l.cantidad, 0) * 100) / 100

const esLinea = (l: unknown): l is LineaCarrito => {
  const x = l as LineaCarrito
  return (
    !!x &&
    typeof x.slug === 'string' &&
    typeof x.nombre === 'string' &&
    typeof x.precio === 'number' &&
    typeof x.cantidad === 'number' &&
    x.cantidad > 0 &&
    !!x.unidad &&
    typeof x.unidad.decimales === 'number'
  )
}

/** Lee el carrito guardado. Datos corruptos o de otra versión → carrito vacío. */
export function desdeTexto(texto: string | null): Carrito {
  if (!texto) return { ...CARRITO_VACIO, lineas: [] }
  try {
    const c = JSON.parse(texto) as Carrito
    return {
      sucursalId: typeof c?.sucursalId === 'string' ? c.sucursalId : null,
      lineas: Array.isArray(c?.lineas) ? c.lineas.filter(esLinea) : [],
    }
  } catch {
    return { ...CARRITO_VACIO, lineas: [] }
  }
}

type Almacen = Pick<Storage, 'getItem' | 'setItem'>

const almacenLocal = (): Almacen | null => {
  try {
    return globalThis.localStorage ?? null
  } catch {
    return null
  }
}

export function leerCarrito(almacen: Almacen | null = almacenLocal()): Carrito {
  try {
    return desdeTexto(almacen?.getItem(CLAVE_CARRITO) ?? null)
  } catch {
    return desdeTexto(null)
  }
}

/** Guarda el carrito; sin almacenamiento (modo privado, cuota llena) queda solo en memoria. */
export function guardarCarrito(c: Carrito, almacen: Almacen | null = almacenLocal()): boolean {
  try {
    if (!almacen) return false
    almacen.setItem(CLAVE_CARRITO, JSON.stringify(c))
    return true
  } catch {
    return false
  }
}
