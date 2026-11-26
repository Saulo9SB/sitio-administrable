/**
 * URLs de las imágenes en R2 (PUB-005). Cada imagen subida se guarda en variantes WebP:
 * `<clave>/400.webp`, `<clave>/800.webp` y `<clave>/1600.webp` (doc 01 §10).
 */
export const ANCHOS = [400, 800, 1600] as const
export type Ancho = (typeof ANCHOS)[number]

/** Quita barras sobrantes para unir origen y clave sin `//`. */
function unir(origen: string, clave: string): string {
  return `${origen.replace(/\/+$/, '')}/${clave.replace(/^\/+|\/+$/g, '')}`
}

export function urlImagen(origen: string, clave: string, ancho: Ancho): string {
  return `${unir(origen, clave)}/${ancho}.webp`
}

/** `srcset` con las tres variantes: "…/400.webp 400w, …/800.webp 800w, …/1600.webp 1600w". */
export function srcsetImagen(origen: string, clave: string): string {
  return ANCHOS.map((a) => `${urlImagen(origen, clave, a)} ${a}w`).join(', ')
}
