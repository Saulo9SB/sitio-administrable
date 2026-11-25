import { describe, expect, it } from 'vitest'
import { contraste, generarEscala, generarTema, hexAOklch, luminancia, NEUTROS, PALETAS_PREDEFINIDAS, PASOS } from '../src'
import { paresQueFallan } from './verificar'

/** Generador pseudoaleatorio con semilla (mulberry32): la prueba es reproducible. */
function mulberry32(semilla: number) {
  let a = semilla
  return () => {
    a = (a + 0x6d2b79f5) | 0
    let t = Math.imul(a ^ (a >>> 15), 1 | a)
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296
  }
}
const hexAleatorio = (r: () => number) => '#' + Math.floor(r() * 0x1000000).toString(16).padStart(6, '0')

describe('generarEscala (INF-019)', () => {
  it('genera los 11 pasos, del más claro al más oscuro, conservando el tono', () => {
    const escala = generarEscala('#2e6a4f')
    expect(Object.keys(escala).map(Number)).toEqual([...PASOS])
    const lum = PASOS.map((p) => luminancia(escala[p]))
    for (let i = 1; i < lum.length; i++) expect(lum[i]!).toBeLessThan(lum[i - 1]!)
    const tono = hexAOklch('#2e6a4f').h
    for (const p of [300, 500, 700] as const) expect(Math.abs(hexAOklch(escala[p]).h - tono)).toBeLessThan(3)
  })

  it('un gris da una escala de grises', () => {
    for (const hex of Object.values(generarEscala('#808080'))) expect(hexAOklch(hex).c).toBeLessThan(0.005)
  })
})

describe('paletas predefinidas', () => {
  it.each(PALETAS_PREDEFINIDAS.map((p) => [p.nombre, p] as const))('%s cumple todo sin ajustes', (_n, paleta) => {
    const tema = generarTema(paleta)
    expect(paresQueFallan(tema)).toEqual([])
    expect(tema.ajustado).toBe(false)
    expect(tema.claro.primary).toBe(paleta.marca)
    expect(tema.claro.accent).toBe(paleta.acento)
  })

  it('el resultado de cada paleta es estable (snapshot)', () => {
    const resultado = Object.fromEntries(PALETAS_PREDEFINIDAS.map((p) => [p.clave, generarTema(p)]))
    expect(resultado).toMatchSnapshot()
  })
})

describe('contraste garantizado (INF-020)', () => {
  it.each([
    ['amarillo como acento', '#1d4f80', '#ffff00'],
    ['blanco y blanco', '#ffffff', '#ffffff'],
    ['negro y negro', '#000000', '#000000'],
    ['gris medio', '#808080', '#808080'],
    ['marca amarilla', '#f2b705', '#1f9e86'],
    ['acento muy oscuro', '#1d4f80', '#1a0a00'],
  ])('%s', (_n, marca, acento) => {
    expect(paresQueFallan(generarTema({ marca, acento }))).toEqual([])
  })

  it('un acento amarillo (1.7:1) se ajusta a ≥ 3:1 y se marca como ajustado', () => {
    expect(contraste('#f2b705', NEUTROS.claro.bg)).toBeLessThan(3)
    const tema = generarTema({ marca: '#9c1f55', acento: '#f2b705' })
    expect(tema.acento).toMatchObject({ original: '#f2b705', ajustado: true })
    expect(contraste(tema.claro.accent, NEUTROS.claro.bg)).toBeGreaterThanOrEqual(3)
    expect(tema.ajustado).toBe(true)
    expect(tema.marca.ajustado).toBe(false)
  })

  it('el ajuste solo mueve la luminosidad: el tono se conserva', () => {
    const tema = generarTema({ marca: '#7cc4a0', acento: '#dd620b' }) // verde claro: se oscurece
    expect(tema.marca.ajustado).toBe(true)
    expect(Math.abs(hexAOklch(tema.claro.primary).h - hexAOklch('#7cc4a0').h)).toBeLessThan(3)
  })

  it('1,000 pares de colores aleatorios cumplen todos los pares en claro y oscuro', () => {
    const r = mulberry32(20261125)
    const fallas: string[] = []
    for (let i = 0; i < 1000; i++) {
      const colores = { marca: hexAleatorio(r), acento: hexAleatorio(r) }
      const f = paresQueFallan(generarTema(colores))
      if (f.length) fallas.push(`${colores.marca}/${colores.acento}: ${f.join('; ')}`)
    }
    expect(fallas).toEqual([])
  })

  it('rechaza colores inválidos', () => {
    expect(() => generarTema({ marca: 'azul', acento: '#dd620b' })).toThrow(TypeError)
  })
})
