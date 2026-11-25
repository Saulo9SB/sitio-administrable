/**
 * Conversión de color sRGB ⇄ OKLab/OKLCH (Björn Ottosson, https://bottosson.github.io/posts/oklab/)
 * y contraste WCAG 2.x. Sin dependencias: corre igual en el navegador, en Node y en Cloudflare.
 */

export interface Oklch {
  /** Luminosidad percibida, 0 (negro) a 1 (blanco). */
  l: number
  /** Croma (saturación), 0 = gris. En sRGB rara vez pasa de 0.37. */
  c: number
  /** Tono en grados, 0–360. */
  h: number
}

type Rgb = [number, number, number]

const HEX = /^#?([0-9a-f]{6}|[0-9a-f]{3})$/i

/** Normaliza un color hexadecimal a `#rrggbb` en minúsculas. Lanza `TypeError` si no es válido. */
export function normalizarHex(hex: string): string {
  const m = HEX.exec(hex.trim())
  if (!m?.[1]) throw new TypeError(`Color inválido: "${hex}". Usa el formato #rrggbb.`)
  const v = m[1].toLowerCase()
  return '#' + (v.length === 3 ? [...v].map((ch) => ch + ch).join('') : v)
}

export function esHexValido(hex: string): boolean {
  return HEX.test(hex.trim())
}

function hexARgb(hex: string): Rgb {
  const v = normalizarHex(hex)
  return [1, 3, 5].map((i) => parseInt(v.slice(i, i + 2), 16) / 255) as Rgb
}

function rgbAHex(rgb: Rgb): string {
  return (
    '#' +
    rgb
      .map((x) =>
        Math.round(Math.min(1, Math.max(0, x)) * 255)
          .toString(16)
          .padStart(2, '0'),
      )
      .join('')
  )
}

const aLineal = (c: number) => (c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4)
const aGamma = (c: number) => (c <= 0.0031308 ? 12.92 * c : 1.055 * c ** (1 / 2.4) - 0.055)

function linealAOklab([r, g, b]: Rgb): Rgb {
  const l = Math.cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b)
  const m = Math.cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b)
  const s = Math.cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b)
  return [
    0.2104542553 * l + 0.793617785 * m - 0.0040720468 * s,
    1.9779984951 * l - 2.428592205 * m + 0.4505937099 * s,
    0.0259040371 * l + 0.7827717662 * m - 0.808675766 * s,
  ]
}

function oklabALineal([L, a, b]: Rgb): Rgb {
  const l = (L + 0.3963377774 * a + 0.2158037573 * b) ** 3
  const m = (L - 0.1055613458 * a - 0.0638541728 * b) ** 3
  const s = (L - 0.0894841775 * a - 1.291485548 * b) ** 3
  return [
    4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
    -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
    -0.0041960863 * l - 0.7034186147 * m + 1.707614701 * s,
  ]
}

export function hexAOklch(hex: string): Oklch {
  const [L, a, b] = linealAOklab(hexARgb(hex).map(aLineal) as Rgb)
  const c = Math.hypot(a, b)
  const h = c < 1e-4 ? 0 : ((Math.atan2(b, a) * 180) / Math.PI + 360) % 360
  return { l: L, c, h }
}

function oklchALineal({ l, c, h }: Oklch): Rgb {
  const rad = (h * Math.PI) / 180
  return oklabALineal([l, c * Math.cos(rad), c * Math.sin(rad)])
}

const EPS = 1e-6
const enGamut = (rgb: Rgb) => rgb.every((x) => x >= -EPS && x <= 1 + EPS)

/**
 * Convierte OKLCH a hex. Si el color cae fuera de sRGB, baja el croma (búsqueda binaria)
 * conservando luminosidad y tono, en vez de recortar cada canal (que cambiaría el tono).
 */
export function oklchAHex(color: Oklch): string {
  const l = Math.min(1, Math.max(0, color.l))
  let c = Math.max(0, color.c)
  if (!enGamut(oklchALineal({ l, c, h: color.h }))) {
    let lo = 0
    let hi = c
    for (let i = 0; i < 24; i++) {
      const mid = (lo + hi) / 2
      if (enGamut(oklchALineal({ l, c: mid, h: color.h }))) lo = mid
      else hi = mid
    }
    c = lo
  }
  return rgbAHex(oklchALineal({ l, c, h: color.h }).map(aGamma) as Rgb)
}

/** Luminancia relativa WCAG 2.x. */
export function luminancia(hex: string): number {
  const [r, g, b] = hexARgb(hex).map(aLineal) as Rgb
  return 0.2126 * r + 0.7152 * g + 0.0722 * b
}

/** Relación de contraste WCAG 2.x entre dos colores (1 a 21). */
export function contraste(a: string, b: string): number {
  const [x, y] = [luminancia(a), luminancia(b)].sort((p, q) => q - p) as [number, number]
  return (x + 0.05) / (y + 0.05)
}
