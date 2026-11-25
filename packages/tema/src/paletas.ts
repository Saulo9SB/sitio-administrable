import type { ColoresTema } from './tema'

export interface PaletaPredefinida extends ColoresTema {
  clave: string
  nombre: string
}

/**
 * Paletas de ejemplo del sistema de diseño ("Giros y marcas"). Son la semilla de la tabla
 * paleta_tema (DB-047): si cambian aquí, cambian allá.
 */
export const PALETAS_PREDEFINIDAS: readonly PaletaPredefinida[] = [
  { clave: 'base', nombre: 'Base', marca: '#1d4f80', acento: '#dd620b' },
  { clave: 'ferreteria', nombre: 'Ferretería', marca: '#1d4f80', acento: '#dd620b' },
  { clave: 'floreria', nombre: 'Florería', marca: '#2e6a4f', acento: '#e2577a' },
  { clave: 'dulceria', nombre: 'Dulcería', marca: '#9c1f55', acento: '#1f9e86' },
]

export const PALETA_BASE: PaletaPredefinida = PALETAS_PREDEFINIDAS[0]!
