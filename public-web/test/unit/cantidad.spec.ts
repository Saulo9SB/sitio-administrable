import { describe, expect, it } from 'vitest'
import {
  maximoValido,
  normalizarCantidad,
  parsearCantidad,
  pasoCantidad,
  type ReglaUnidad,
} from '../../app/utils/cantidad'

// Unidades de ejemplo del sistema de diseño (Giros y marcas).
const PIEZA: ReglaUnidad = { minimo: 1, incremento: 1, decimales: 0, unidad: 'pza' }
const METRO: ReglaUnidad = { minimo: 0.5, incremento: 0.5, decimales: 1, unidad: 'm' }
const KILO: ReglaUnidad = { minimo: 0.25, incremento: 0.25, decimales: 3, unidad: 'kg' }

describe('parsearCantidad', () => {
  it.each([
    ['3', 3],
    ['1.5', 1.5],
    ['1,5', 1.5],
    [' 2 ', 2],
    ['.5', 0.5],
    ['1.', 1],
  ])('%j → %s', (texto, valor) => expect(parsearCantidad(texto)).toBe(valor))

  it.each(['', 'abc', '-1', '1.2.3', '1e3', '½'])('rechaza %j', (texto) => expect(parsearCantidad(texto)).toBeNull())
})

describe('normalizarCantidad (RN-C05)', () => {
  it("'1.25' en una unidad sin decimales se corrige a 1 con mensaje (escenario de la tarea)", () => {
    expect(normalizarCantidad(1.25, PIEZA, 50)).toEqual({
      valor: 1,
      motivo: 'decimales',
      mensaje: 'Ajustamos a 1 pza: se vende en cantidades enteras.',
    })
  })

  it('una cantidad válida pasa sin mensaje', () => {
    expect(normalizarCantidad(15, METRO, 120)).toEqual({ valor: 15, motivo: null, mensaje: null })
    expect(normalizarCantidad(1.75, KILO, 10)).toEqual({ valor: 1.75, motivo: null, mensaje: null })
  })

  it('fuera del incremento va al múltiplo válido más cercano', () => {
    expect(normalizarCantidad(1.3, METRO, 120)).toMatchObject({ valor: 1.5, motivo: 'incremento' })
    expect(normalizarCantidad(1.375, KILO, 10)).toMatchObject({
      valor: 1.5,
      motivo: 'incremento',
      mensaje: 'Ajustamos a 1.500 kg: se vende de 0.250 en 0.250 kg.',
    })
  })

  it('más decimales de los permitidos se redondea a la precisión de la unidad', () => {
    expect(normalizarCantidad(1.04, METRO, 120)).toMatchObject({ valor: 1, motivo: 'decimales' })
  })

  it('por debajo del mínimo sube al mínimo', () => {
    expect(normalizarCantidad(0, METRO, 120)).toMatchObject({ valor: 0.5, motivo: 'minimo', mensaje: 'La cantidad mínima es 0.5 m.' })
  })

  it('nunca supera el disponible (bajado al último múltiplo válido)', () => {
    expect(normalizarCantidad(20, METRO, 12.7)).toMatchObject({
      valor: 12.5,
      motivo: 'maximo',
      mensaje: 'Solo hay 12.5 m disponibles.',
    })
  })

  it('nunca supera 999 aunque haya más existencias', () => {
    expect(normalizarCantidad(5000, PIEZA, 10_000)).toMatchObject({
      valor: 999,
      motivo: 'maximo',
      mensaje: 'La cantidad máxima por producto es 999 pza.',
    })
  })

  it('sin existencias suficientes para el mínimo no hay cantidad válida', () => {
    expect(normalizarCantidad(1, METRO, 0.3)).toEqual({ valor: null, motivo: null, mensaje: null })
    expect(maximoValido(METRO, 0.3)).toBeNull()
  })

  it('sin errores de punto flotante en sumas sucesivas', () => {
    let v = 0.25
    for (let i = 0; i < 11; i++) v = pasoCantidad(v, 1, KILO, 100)!
    expect(v).toBe(3) // 0.25 + 11 × 0.25, exacto
  })
})

describe('pasoCantidad', () => {
  it('suma y resta un incremento sin salir de los límites', () => {
    expect(pasoCantidad(1, 1, METRO, 120)).toBe(1.5)
    expect(pasoCantidad(0.5, -1, METRO, 120)).toBe(0.5)
    expect(pasoCantidad(12.5, 1, METRO, 12.5)).toBe(12.5)
  })
})
