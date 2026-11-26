/**
 * ADM-018: redes sociales del footer (API-027). La lista de dominios es la misma que
 * `Redes.Dominios` de la API (RN-21): si la URL no es de la red elegida, la API guarda igual y
 * responde el aviso `dominio_no_coincide`; aquí se advierte antes de guardar, con la misma regla.
 */

export const REDES = [
  'facebook',
  'instagram',
  'tiktok',
  'youtube',
  'linkedin',
  'x',
  'otra',
] as const
export type Red = (typeof REDES)[number]

/** Máximo de redes en el footer (RN-22, `SocialLink.MaxLinks`). */
export const MAX_REDES = 10

/** Límites de la API (`SocialLink.LabelMaxLength` y `FooterSettings.UrlMaxLength`). */
export const LABEL_MAX = 40
export const URL_MAX = 500

export const NOMBRES_RED: Record<Red, string> = {
  facebook: 'Facebook',
  instagram: 'Instagram',
  tiktok: 'TikTok',
  youtube: 'YouTube',
  linkedin: 'LinkedIn',
  x: 'X',
  otra: 'Otra',
}

export const DOMINIOS_RED: Partial<Record<Red, readonly string[]>> = {
  facebook: ['facebook.com', 'fb.com', 'fb.me'],
  instagram: ['instagram.com', 'instagr.am'],
  tiktok: ['tiktok.com'],
  youtube: ['youtube.com', 'youtu.be'],
  linkedin: ['linkedin.com'],
  x: ['x.com', 'twitter.com'],
}

/** Icono de PrimeIcons de cada red (el sitio público usa un globo para las que no tienen). */
export const ICONOS_RED: Record<Red, string> = {
  facebook: 'pi pi-facebook',
  instagram: 'pi pi-instagram',
  tiktok: 'pi pi-tiktok',
  youtube: 'pi pi-youtube',
  linkedin: 'pi pi-linkedin',
  x: 'pi pi-twitter',
  otra: 'pi pi-globe',
}

/** Respuesta de `/footer/social-links` (RedSocialResponse). */
export interface RedSocialApi {
  id: string
  network: string
  label: string | null
  url: string
  sortOrder: number
  isVisible: boolean
  avisos: string[]
}

export const AVISO_DOMINIO = 'dominio_no_coincide'

/** RN-21: ¿la URL es de la red elegida? "otra" (o una red desconocida) acepta cualquier dominio. */
export function dominioCoincide(red: string, url: string): boolean {
  const dominios = DOMINIOS_RED[red as Red]
  if (!dominios) return true
  let host: string
  try {
    host = new URL(url.trim()).hostname.toLowerCase()
  } catch {
    return false
  }
  return dominios.some((d) => host === d || host.endsWith(`.${d}`))
}

export function nombreRed(red: string, label: string | null): string {
  return label || NOMBRES_RED[red as Red] || red
}

export function mensajeDominio(red: string): string {
  const dominios = DOMINIOS_RED[red as Red] ?? []
  return `Esta dirección no parece de ${nombreRed(red, null)} (${dominios.join(', ')}). Puedes guardarla, pero revisa que sea correcta.`
}

export function iconoRed(red: string): string {
  return ICONOS_RED[red as Red] ?? 'pi pi-globe'
}
