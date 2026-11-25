import { describe, expect, it } from 'vitest'
import { contraste, esHexValido, hexAOklch, normalizarHex, oklchAHex } from '../src'

describe('normalizarHex', () => {
  it('acepta #rgb, #rrggbb, sin # y en mayúsculas', () => {
    expect(normalizarHex('#ABC')).toBe('#aabbcc')
    expect(normalizarHex('1D4F80')).toBe('#1d4f80')
    expect(normalizarHex('  #1d4f80 ')).toBe('#1d4f80')
  })

  it.each(['', 'rojo', '#12345', '#1234567', '#ggg000', 'rgb(0,0,0)'])('rechaza %j', (v) => {
    expect(() => normalizarHex(v)).toThrow(TypeError)
    expect(esHexValido(v)).toBe(false)
  })
})

describe('contraste (WCAG 2.x)', () => {
  it('negro sobre blanco es 21:1 y un color consigo mismo 1:1', () => {
    expect(contraste('#000000', '#ffffff')).toBeCloseTo(21, 5)
    expect(contraste('#1d4f80', '#1d4f80')).toBeCloseTo(1, 5)
  })

  it('coincide con un valor de referencia conocido', () => {
    // #767676 sobre blanco es el gris más claro que pasa 4.5:1.
    expect(contraste('#767676', '#ffffff')).toBeCloseTo(4.54, 2)
  })
})

describe('OKLCH', () => {
  it.each(['#1d4f80', '#dd620b', '#2e6a4f', '#e2577a', '#9c1f55', '#1f9e86', '#ffffff', '#000000', '#808080'])(
    'ida y vuelta sin pérdida: %s',
    (hex) => {
      expect(oklchAHex(hexAOklch(hex))).toBe(hex)
    },
  )

  it('blanco es L≈1 sin croma', () => {
    const { l, c } = hexAOklch('#ffffff')
    expect(l).toBeCloseTo(1, 3)
    expect(c).toBeLessThan(1e-3)
  })

  it('fuera de gamut baja el croma y conserva luminosidad y tono', () => {
    const hex = oklchAHex({ l: 0.7, c: 0.4, h: 145 }) // verde imposible en sRGB
    const real = hexAOklch(hex)
    expect(hex).toMatch(/^#[0-9a-f]{6}$/)
    expect(real.l).toBeCloseTo(0.7, 2)
    expect(Math.abs(real.h - 145)).toBeLessThan(2)
    expect(real.c).toBeLessThan(0.4)
  })
})
