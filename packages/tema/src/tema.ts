import { contraste, hexAOklch, normalizarHex, oklchAHex, type Oklch } from './color'

/** Pasos de la escala, como en PrimeVue/Aura y Tailwind. */
export const PASOS = [50, 100, 200, 300, 400, 500, 600, 700, 800, 900, 950] as const
export type Paso = (typeof PASOS)[number]
export type Escala = Record<Paso, string>

// Luminosidad OKLCH objetivo por paso y cuánto croma conserva (los extremos se desaturan
// para que los fondos claros no se vean chillones ni los oscuros sucios).
const L_PASO: Record<Paso, number> = {
  50: 0.97, 100: 0.94, 200: 0.88, 300: 0.8, 400: 0.71, 500: 0.62, 600: 0.54, 700: 0.46, 800: 0.39, 900: 0.32, 950: 0.24,
}
const C_PASO: Record<Paso, number> = {
  50: 0.25, 100: 0.4, 200: 0.6, 300: 0.8, 400: 1, 500: 1, 600: 1, 700: 1, 800: 0.95, 900: 0.85, 950: 0.75,
}

/** Escala 50–950 de un color, conservando su tono. */
export function generarEscala(hex: string): Escala {
  const { c, h } = hexAOklch(hex)
  return Object.fromEntries(PASOS.map((p) => [p, oklchAHex({ l: L_PASO[p], c: c * C_PASO[p], h })])) as Escala
}

/**
 * Colores fijos del sistema de diseño "Tienda local" (tokens.json). No los genera la marca:
 * así un estado (pagado, cancelado, error) nunca se confunde con el color del negocio.
 */
export const NEUTROS = {
  claro: { bg: '#f6f5f2', surface: '#ffffff', sunken: '#eeece7', tinta: '#1c1b19' },
  oscuro: { bg: '#121417', surface: '#1b1e22', sunken: '#24282d', tinta: '#1c1b19' },
} as const

/** Contrastes mínimos que el tema generado siempre cumple (WCAG 2.2 AA). */
export const MINIMOS = { texto: 4.5, relleno: 3 } as const

export interface TokensTema {
  primary: string
  'primary-hover': string
  'on-primary': string
  'primary-soft': string
  accent: string
  'on-accent': string
  'accent-text': string
  'accent-soft': string
  'focus-ring': string
}

export interface AjusteColor {
  /** Color capturado por el negocio (normalizado). Se usa tal cual en el logo y rellenos grandes. */
  original: string
  /** Color que usa la interfaz en el tema claro. */
  usado: string
  /** `true` si hubo que mover su luminosidad para cumplir el contraste. */
  ajustado: boolean
}

export interface Tema {
  claro: TokensTema
  oscuro: TokensTema
  escalas: { marca: Escala; acento: Escala }
  marca: AjusteColor
  acento: AjusteColor
  /** `true` si se ajustó la marca o el acento: el admin debe avisarlo. */
  ajustado: boolean
}

export interface ColoresTema {
  /** Color principal del negocio (`#rrggbb`). */
  marca: string
  /** Color de acento: Agregar, contador del carrito, badge Nuevo. */
  acento: string
}

const PASO_L = 0.002

/**
 * Mueve la luminosidad de `base` en `dir` (−1 oscurece, +1 aclara) hasta que `cumple` sea
 * verdadero. Si el color ya cumple, lo devuelve sin tocar. Siempre termina: en L=0 (negro) o
 * L=1 (blanco) las condiciones que se piden aquí se cumplen.
 */
function ajustarL(inicial: string, base: Oklch, dir: -1 | 1, cumple: (hex: string) => boolean): string {
  if (cumple(inicial)) return inicial
  for (let l = base.l; l >= 0 && l <= 1; l += dir * PASO_L) {
    const hex = oklchAHex({ ...base, l })
    if (cumple(hex)) return hex
  }
  // Sin croma, para los casos en que el gamut impide llegar con el tono original.
  for (let l = base.l; l >= 0 && l <= 1; l += dir * PASO_L) {
    const hex = oklchAHex({ l, c: 0, h: 0 })
    if (cumple(hex)) return hex
  }
  return dir < 0 ? '#000000' : '#ffffff'
}

const conColor = (o: Oklch, l: number, cMax: number, factor = 1): Oklch => ({ l, c: Math.min(o.c * factor, cMax), h: o.h })
const todos = (hex: string, fondos: readonly string[], min: number) => fondos.every((f) => contraste(hex, f) >= min)

/**
 * Genera los tokens de marca del sistema de diseño a partir de dos colores, en claro y oscuro,
 * con contraste AA garantizado (ver MINIMOS). Lanza `TypeError` si un color no es hex válido.
 */
export function generarTema({ marca, acento }: ColoresTema): Tema {
  const m0 = normalizarHex(marca)
  const a0 = normalizarHex(acento)
  const m = hexAOklch(m0)
  const a = hexAOklch(a0)
  const { claro: C, oscuro: O } = NEUTROS
  const T = MINIMOS.texto
  const R = MINIMOS.relleno

  // ---- Marca, tema claro: texto blanco encima y legible como texto sobre las superficies.
  const primarySoft = oklchAHex(conColor(m, 0.95, 0.04, 0.3))
  const primary = ajustarL(m0, m, -1, (hex) =>
    contraste('#ffffff', hex) >= T && todos(hex, [C.bg, C.surface, C.sunken, primarySoft], T),
  )
  const p = hexAOklch(primary)
  const primaryHover = ajustarL(oklchAHex({ ...p, l: p.l - 0.07 }), { ...p, l: p.l - 0.07 }, -1, (hex) => contraste('#ffffff', hex) >= T)

  // ---- Marca, tema oscuro: tono claro del mismo color, con tinta oscura del mismo tono encima.
  const onPrimaryOscuro = oklchAHex(conColor(m, 0.2, 0.05))
  const primarySoftOscuro = oklchAHex(conColor(m, 0.28, 0.06, 0.4))
  const baseOscuro = conColor(m, Math.max(0.74, m.l), 0.16)
  const primaryOscuro = ajustarL(oklchAHex(baseOscuro), baseOscuro, 1, (hex) =>
    contraste(onPrimaryOscuro, hex) >= T && todos(hex, [O.bg, O.surface, O.sunken, primarySoftOscuro], T),
  )
  const po = hexAOklch(primaryOscuro)
  const primaryHoverOscuro = oklchAHex({ ...po, l: Math.min(0.95, po.l + 0.07) })

  // ---- Acento, tema claro: relleno ≥ 3:1 sobre el fondo y tinta oscura encima ≥ 4.5:1.
  // La ventana de luminancia es angosta: si es muy claro se oscurece, si es muy oscuro se aclara.
  const cumpleAcento = (hex: string) => todos(hex, [C.bg, C.surface], R) && contraste(C.tinta, hex) >= T
  const accent = ajustarL(a0, a, todos(a0, [C.bg, C.surface], R) ? 1 : -1, cumpleAcento)
  const accentSoft = oklchAHex(conColor(a, 0.95, 0.05, 0.35))
  const accentText = ajustarL(accent, hexAOklch(accent), -1, (hex) => todos(hex, [C.bg, C.surface, C.sunken, accentSoft], T))

  // ---- Acento, tema oscuro.
  const accentSoftOscuro = oklchAHex(conColor(a, 0.27, 0.06, 0.4))
  const accentOscuro = ajustarL(a0, a, 1, (hex) => todos(hex, [O.bg, O.surface, O.sunken], R) && contraste(O.tinta, hex) >= T)
  const accentTextOscuro = ajustarL(accentOscuro, hexAOklch(accentOscuro), 1, (hex) =>
    todos(hex, [O.bg, O.surface, O.sunken, accentSoftOscuro], T),
  )

  const marcaAjuste: AjusteColor = { original: m0, usado: primary, ajustado: primary !== m0 }
  const acentoAjuste: AjusteColor = { original: a0, usado: accent, ajustado: accent !== a0 }

  return {
    claro: {
      primary,
      'primary-hover': primaryHover,
      'on-primary': '#ffffff',
      'primary-soft': primarySoft,
      accent,
      'on-accent': C.tinta,
      'accent-text': accentText,
      'accent-soft': accentSoft,
      'focus-ring': primary,
    },
    oscuro: {
      primary: primaryOscuro,
      'primary-hover': primaryHoverOscuro,
      'on-primary': onPrimaryOscuro,
      'primary-soft': primarySoftOscuro,
      accent: accentOscuro,
      'on-accent': O.tinta,
      'accent-text': accentTextOscuro,
      'accent-soft': accentSoftOscuro,
      'focus-ring': primaryHoverOscuro,
    },
    escalas: { marca: generarEscala(primary), acento: generarEscala(accent) },
    marca: marcaAjuste,
    acento: acentoAjuste,
    ajustado: marcaAjuste.ajustado || acentoAjuste.ajustado,
  }
}
