/**
 * Reglas de imagen en el navegador (ADM-013), las mismas que aplica la API (API-016): así el
 * usuario se entera antes de subir. La API vuelve a validar siempre.
 */
export type UsoImagen = 'hero' | 'seccion' | 'producto' | 'logo'

export const TAMANO_MAXIMO = 5 * 1024 * 1024

export const ANCHO_MINIMO: Record<UsoImagen, number> = {
  hero: 1600,
  seccion: 800,
  producto: 800,
  logo: 200,
}

export type FormatoImagen = 'jpeg' | 'png' | 'webp'

/** Formato según los primeros bytes (no la extensión): JPG, PNG o WebP; si no, `undefined`. */
export function formatoPorFirma(b: Uint8Array): FormatoImagen | undefined {
  if (b.length >= 3 && b[0] === 0xff && b[1] === 0xd8 && b[2] === 0xff) return 'jpeg'
  const png = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]
  if (b.length >= 8 && png.every((v, i) => b[i] === v)) return 'png'
  const ascii = (desde: number, hasta: number) => String.fromCharCode(...b.slice(desde, hasta))
  if (b.length >= 12 && ascii(0, 4) === 'RIFF' && ascii(8, 12) === 'WEBP') return 'webp'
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
  { ok: true; formato: FormatoImagen; dimensiones: Dimensiones } | { ok: false; error: string }

export async function validarImagen(
  archivo: File,
  uso: UsoImagen,
  dimensiones: (archivo: Blob) => Promise<Dimensiones> = leerDimensiones,
): Promise<ResultadoValidacion> {
  if (archivo.size > TAMANO_MAXIMO)
    return { ok: false, error: 'La imagen pesa más de 5 MB. Redúcela antes de subirla.' }

  const cabecera = new Uint8Array(await archivo.slice(0, 16).arrayBuffer())
  const formato = formatoPorFirma(cabecera)
  if (!formato) return { ok: false, error: 'El archivo no es una imagen JPG, PNG o WebP.' }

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
