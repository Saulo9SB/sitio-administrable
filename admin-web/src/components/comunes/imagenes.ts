/**
 * Reglas de imagen en el navegador (ADM-013), las mismas que aplica la API (API-016): así el
 * usuario se entera antes de subir. La API vuelve a validar siempre.
 * ADM-041: el logo admite además SVG y pesa como máximo 1 MB (API-069).
 */
export type UsoImagen = 'hero' | 'seccion' | 'producto' | 'logo'

export const TAMANO_MAXIMO = 5 * 1024 * 1024

/** Peso máximo por uso: el logo (API-069) tiene un límite menor que el resto. */
export const TAMANO_MAXIMO_POR_USO: Record<UsoImagen, number> = {
  hero: TAMANO_MAXIMO,
  seccion: TAMANO_MAXIMO,
  producto: TAMANO_MAXIMO,
  logo: 1024 * 1024,
}

export const ANCHO_MINIMO: Record<UsoImagen, number> = {
  hero: 1600,
  seccion: 800,
  producto: 800,
  logo: 200,
}

export type FormatoImagen = 'jpeg' | 'png' | 'webp' | 'svg'

/** Formatos que acepta cada uso. El logo no acepta JPG (la API lo rechaza) pero sí SVG. */
export const FORMATOS_POR_USO: Record<UsoImagen, readonly FormatoImagen[]> = {
  hero: ['jpeg', 'png', 'webp'],
  seccion: ['jpeg', 'png', 'webp'],
  producto: ['jpeg', 'png', 'webp'],
  logo: ['png', 'webp', 'svg'],
}

const NOMBRE_FORMATO: Record<FormatoImagen, string> = {
  jpeg: 'JPG',
  png: 'PNG',
  webp: 'WebP',
  svg: 'SVG',
}

const MIME_FORMATO: Record<FormatoImagen, string> = {
  jpeg: 'image/jpeg',
  png: 'image/png',
  webp: 'image/webp',
  svg: 'image/svg+xml',
}

/** "JPG, PNG o WebP" / "PNG, WebP o SVG". */
export function describirFormatos(uso: UsoImagen): string {
  const nombres = FORMATOS_POR_USO[uso].map((f) => NOMBRE_FORMATO[f])
  return `${nombres.slice(0, -1).join(', ')} o ${nombres[nombres.length - 1]}`
}

/** Valor del atributo `accept` del `<input type="file">`. */
export function aceptarPorUso(uso: UsoImagen): string {
  return FORMATOS_POR_USO[uso].map((f) => MIME_FORMATO[f]).join(',')
}

/** "5 MB" / "1 MB". */
export function describirTamano(uso: UsoImagen): string {
  return `${TAMANO_MAXIMO_POR_USO[uso] / (1024 * 1024)} MB`
}

/** Bytes que se leen del inicio del archivo: bastan para las firmas y para ver si es un SVG. */
const BYTES_CABECERA = 1024

/** ¿El texto del inicio del archivo es un SVG? (`<?xml …?>`, comentarios o `<svg` directo). */
function pareceSvg(b: Uint8Array): boolean {
  const texto = new TextDecoder('utf-8', { fatal: false })
    .decode(b)
    .replace(/^\uFEFF/, '')
    .trimStart()
  return texto.startsWith('<') && /<svg[\s>/]/i.test(texto)
}

/** Formato según los primeros bytes (no la extensión): JPG, PNG, WebP o SVG; si no, `undefined`. */
export function formatoPorFirma(b: Uint8Array): FormatoImagen | undefined {
  if (b.length >= 3 && b[0] === 0xff && b[1] === 0xd8 && b[2] === 0xff) return 'jpeg'
  const png = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]
  if (b.length >= 8 && png.every((v, i) => b[i] === v)) return 'png'
  const ascii = (desde: number, hasta: number) => String.fromCharCode(...b.slice(desde, hasta))
  if (b.length >= 12 && ascii(0, 4) === 'RIFF' && ascii(8, 12) === 'WEBP') return 'webp'
  if (pareceSvg(b)) return 'svg'
  return undefined
}

export interface Dimensiones {
  ancho: number
  alto: number
}

/** Lee ancho y alto decodificando en el navegador. Se puede reemplazar en pruebas. */
export async function leerDimensiones(archivo: Blob): Promise<Dimensiones> {
  const bitmap = await createImageBitmap(archivo)
  const dims = { ancho: bitmap.width, alto: bitmap.height }
  bitmap.close()
  return dims
}

export type ResultadoValidacion =
  { ok: true; formato: FormatoImagen; dimensiones?: Dimensiones } | { ok: false; error: string }

export async function validarImagen(
  archivo: File,
  uso: UsoImagen,
  dimensiones: (archivo: Blob) => Promise<Dimensiones> = leerDimensiones,
): Promise<ResultadoValidacion> {
  if (archivo.size > TAMANO_MAXIMO_POR_USO[uso])
    return {
      ok: false,
      error: `La imagen pesa más de ${describirTamano(uso)}. Redúcela antes de subirla.`,
    }

  const cabecera = new Uint8Array(await archivo.slice(0, BYTES_CABECERA).arrayBuffer())
  const formato = formatoPorFirma(cabecera)
  if (!formato || !FORMATOS_POR_USO[uso].includes(formato))
    return { ok: false, error: `El archivo no es una imagen ${describirFormatos(uso)}.` }

  // Un SVG es vectorial: no tiene ancho mínimo (la API lo revisa por contenido, no por tamaño).
  if (formato === 'svg') return { ok: true, formato }

  let dims: Dimensiones
  try {
    dims = await dimensiones(archivo)
  } catch {
    return { ok: false, error: 'No pudimos leer la imagen; puede estar dañada.' }
  }

  const minimo = ANCHO_MINIMO[uso]
  if (dims.ancho < minimo) {
    return {
      ok: false,
      error: `La imagen mide ${dims.ancho} px de ancho; se necesitan al menos ${minimo} px.`,
    }
  }
  return { ok: true, formato, dimensiones: dims }
}

/**
 * Origen público de las imágenes en R2 (INF-013), el mismo que usa el sitio público
 * (`NUXT_PUBLIC_IMAGES_ORIGIN`). Sin él, las URLs quedan relativas al admin.
 */
export const ORIGEN_IMAGENES = (import.meta.env.VITE_IMAGENES_ORIGEN ?? '').replace(/\/+$/, '')

/** URL de un archivo guardado con su clave completa (logos: `tema/logo/….webp` o `….svg`). */
export function urlArchivo(clave: string): string {
  return `${ORIGEN_IMAGENES}/${clave.replace(/^\/+/, '')}`
}

/** URL de una variante WebP de una imagen recodificada (`<clave>/<ancho>.webp`, doc 01 §10). */
export function urlVariante(clave: string, ancho: 400 | 800 | 1600): string {
  return `${urlArchivo(clave.replace(/\/+$/, ''))}/${ancho}.webp`
}
