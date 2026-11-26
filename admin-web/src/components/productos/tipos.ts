/**
 * ADM-023/ADM-024: tipos del detalle del producto (API-033) y de su galería (API-036), y reglas que
 * el formulario repite en el navegador (las mismas de la API, que vuelve a validar siempre).
 */
export type EstadoProducto = 'borrador' | 'publicado' | 'inactivo'

export interface ImagenProducto {
  id: string
  imagenClave: string
  textoAlternativo: string
  orden: number
  esPrincipal: boolean
  ancho: number
  alto: number
}

export interface ProductoDetalle {
  id: string
  sku: string
  codigoBarras: string | null
  nombre: string
  slug: string
  estado: EstadoProducto
  descripcionCorta: string | null
  descripcion: string | null
  /** Con IVA incluido (RN-PR07). */
  precio: number | null
  claveProdServ: string | null
  unidadMedidaId: string | null
  objetoImpuesto: string | null
  /** 0.16, 0.08, 0 o null (exento). */
  tasaIva: number | null
  venderEnLinea: boolean
  publishedAt: string | null
  categorias: { id: string; nombre: string; esPrincipal: boolean; activa: boolean }[]
  marcas: { id: string; nombre: string; orden: number; activa: boolean }[]
  imagenes: ImagenProducto[]
  /** Lo que impide publicarlo (API-034); vacío = completo. */
  faltantes: string[]
  modificado: { updatedAt: string; updatedBy: string }
}

export const LIMITES_PRODUCTO = {
  nombre: 120,
  slug: 120,
  descripcionCorta: 160,
  descripcion: 5000,
  imagenes: 5,
  alt: { min: 5, max: 150 },
} as const

/** Nombre legible de cada faltante de la API (`producto_incompleto`) y el campo que lo corrige. */
export const FALTANTES: Record<string, { etiqueta: string; campo: string; ayuda?: string }> = {
  precio: { etiqueta: 'Precio', campo: 'precio' },
  categoriaPrincipal: {
    etiqueta: 'Categoría principal activa',
    campo: 'categoriaPrincipalId',
    ayuda: 'elige una categoría para sugerir los datos SAT',
  },
  claveProdServ: { etiqueta: 'Clave producto/servicio SAT', campo: 'claveProdServ' },
  unidadMedida: { etiqueta: 'Unidad de medida', campo: 'unidadMedidaId' },
  objetoImpuesto: { etiqueta: 'Objeto de impuesto', campo: 'objetoImpuesto' },
  imagenPrincipal: { etiqueta: 'Imagen principal', campo: 'imagenes' },
}

export const OBJETOS_IMPUESTO = [
  { valor: '01', etiqueta: '01 — No objeto de impuesto' },
  { valor: '02', etiqueta: '02 — Sí objeto de impuesto' },
  { valor: '03', etiqueta: '03 — Sí objeto, no obligado al desglose' },
]

/** Valores del selector; `exento` = sin tasa (la API la guarda vacía). */
export const TASAS_IVA = [
  { valor: '0.16', etiqueta: '16 %' },
  { valor: '0.08', etiqueta: '8 % (región fronteriza)' },
  { valor: '0', etiqueta: '0 %' },
  { valor: 'exento', etiqueta: 'Exento' },
]

export const tasaATexto = (tasa: number | null) => (tasa === null ? 'exento' : String(tasa))
export const textoATasa = (texto: string) => (texto === 'exento' ? null : Number(texto))

/** EAN-8, UPC-A o EAN-13 con dígito verificador válido (RN-PR06). */
export function codigoBarrasValido(codigo: string): boolean {
  if (!/^(\d{8}|\d{12}|\d{13})$/.test(codigo)) return false
  const digitos = [...codigo].map(Number)
  const verificador = digitos.pop()!
  const suma = digitos.reverse().reduce((total, d, i) => total + d * (i % 2 === 0 ? 3 : 1), 0)
  return (10 - (suma % 10)) % 10 === verificador
}

/** Desglose informativo del precio con IVA: `precio / (1 + tasa)` (doc 06 §3). */
export function desglosarPrecio(precio: number, tasa: number) {
  const sinIva = precio / (1 + tasa)
  return { sinIva, iva: precio - sinIva }
}

/** Error del texto alternativo (5 a 150, como la API), o `undefined` si es válido. */
export function errorAltProducto(alt: string): string | undefined {
  const largo = alt.trim().length
  const { min, max } = LIMITES_PRODUCTO.alt
  if (largo === 0) return 'Escribe el texto alternativo: describe lo que se ve en la imagen.'
  if (largo < min || largo > max)
    return `El texto alternativo debe tener de ${min} a ${max} caracteres.`
  return undefined
}
