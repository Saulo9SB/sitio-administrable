/**
 * ADM-015/016/017: contratos de las secciones del sitio público (API-021 a API-025,
 * `SeccionesRedesContratos.cs`) y límites que valida la API.
 */

export interface Modificacion {
  updatedAt: string
  updatedBy: string
}

/** Diseños de `SectionLayout` (backend), en el texto que acepta y devuelve la API. */
export type DisenoSeccion = 'grid' | 'carousel' | 'alternating'

/** Elemento de `GET /sections` y `PUT /sections/order`. */
export interface SeccionResumen {
  id: string
  sortOrder: number
  title: string | null
  layout: DisenoSeccion
  isVisible: boolean
  imageCount: number
  thumbnailKey: string | null
  modificado: Modificacion
}

export interface ImagenSeccion {
  id: string
  imageKey: string
  altText: string
  caption: string | null
  sortOrder: number
  width: number
  height: number
}

/** Respuesta de `GET/POST/PUT /sections/{id}`, `POST /sections/{id}/images` y del reorden de imágenes. */
export interface Seccion {
  id: string
  sortOrder: number
  title: string | null
  description: string | null
  layout: DisenoSeccion
  isVisible: boolean
  images: ImagenSeccion[]
  modificado: Modificacion
  avisos: string[]
}

/** Respuesta de `DELETE /section-images/{id}` (API-025). */
export interface ImagenSeccionEliminada {
  seccionOculta: boolean
  mensaje: string | null
  seccion: Seccion
}

/** `AvisosContenido.SeccionOcultaSinImagenes`: se pidió visible pero no tiene imágenes (RN-11). */
export const AVISO_OCULTA_SIN_IMAGENES = 'seccion_oculta_sin_imagenes'

/** Límites de la API (Section e ImageLimits). */
export const LIMITES_SECCION = {
  title: 120,
  description: 2000,
  alt: { min: 5, max: 150 },
  leyenda: 300,
  imagenes: 30,
} as const

export interface OpcionDiseno {
  valor: DisenoSeccion
  nombre: string
  descripcion: string
  icono: string
}

/** Un elemento por diseño de `SectionLayout`; el editor dibuja su miniatura. */
export const DISENOS: readonly OpcionDiseno[] = [
  {
    valor: 'grid',
    nombre: 'Cuadrícula',
    descripcion: 'Imágenes en mosaico, del mismo tamaño.',
    icono: 'pi pi-th-large',
  },
  {
    valor: 'carousel',
    nombre: 'Carrusel',
    descripcion: 'Una imagen a la vez, con flechas para pasar.',
    icono: 'pi pi-images',
  },
  {
    valor: 'alternating',
    nombre: 'Alternado',
    descripcion: 'Imagen y texto en filas, alternando de lado.',
    icono: 'pi pi-align-left',
  },
]

/** Nombre visible de una sección (el título es opcional). */
export function nombreSeccion(s: { title: string | null; sortOrder: number }): string {
  return s.title?.trim() || `Sección ${s.sortOrder}`
}

/** Mismo mensaje que la API (`TextosImagen.ErrorAlt`). */
export function errorAlt(alt: string): string | undefined {
  const limpio = alt.trim()
  if (!limpio) return 'Es obligatorio.'
  const { min, max } = LIMITES_SECCION.alt
  if (limpio.length < min || limpio.length > max)
    return `Debe tener entre ${min} y ${max} caracteres.`
  return undefined
}

/** Mismo mensaje que la API (`TextosImagen.ErrorLeyenda`). */
export function errorLeyenda(leyenda: string): string | undefined {
  return leyenda.trim().length > LIMITES_SECCION.leyenda
    ? `Máximo ${LIMITES_SECCION.leyenda} caracteres.`
    : undefined
}
