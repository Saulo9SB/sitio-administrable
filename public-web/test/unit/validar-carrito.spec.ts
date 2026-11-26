import { describe, expect, it, vi } from 'vitest'

import type { Sql } from '../../server/utils/db'
import { comparar, leerEntrada, MAXIMO_LINEAS, validarCarrito } from '../../server/utils/carrito'

const SUCURSAL = '0193f7a2-0000-7000-8000-000000000001'
const linea = (slug: string, cantidad = 1, precio = 10) => ({ slug, cantidad, precio })

describe('POST /api/cart/validate (PUB-023)', () => {
  it('acepta un carrito bien formado', () => {
    expect(leerEntrada({ sucursal: SUCURSAL.toUpperCase(), lineas: [linea('martillo', 1.5)] })).toEqual({
      sucursal: SUCURSAL,
      lineas: [{ slug: 'martillo', cantidad: 1.5, precio: 10 }],
    })
  })

  it.each([
    [null],
    [{ lineas: [linea('a')] }],
    [{ sucursal: 'centro', lineas: [linea('a')] }],
    [{ sucursal: SUCURSAL, lineas: [] }],
    [{ sucursal: SUCURSAL, lineas: [linea('a', 0)] }],
    [{ sucursal: SUCURSAL, lineas: [linea('../x')] }],
    [{ sucursal: SUCURSAL, lineas: [{ slug: 'a', cantidad: '1', precio: 1 }] }],
    [{ sucursal: SUCURSAL, lineas: Array.from({ length: MAXIMO_LINEAS + 1 }, (_, i) => linea(`p${i}`)) }],
  ])('cuerpo inválido %# → 400', (cuerpo) => {
    expect(() => leerEntrada(cuerpo)).toThrowError(expect.objectContaining({ statusCode: 400 }))
  })

  it('marca precio cambiado, disponible insuficiente y producto despublicado', () => {
    const r = comparar(
      [linea('a', 2, 10), linea('b', 5, 3), linea('c', 1, 7), linea('d', 1, 4)],
      [
        { slug: 'a', precio: 12, disponible: 10 },
        { slug: 'b', precio: 3, disponible: 2 },
        { slug: 'd', precio: 4, disponible: 9 },
      ],
    )
    expect(r.hayCambios).toBe(true)
    expect(r.lineas.map((l) => [l.slug, l.cambios])).toEqual([
      ['a', ['precio']],
      ['b', ['disponible']],
      ['c', ['no_disponible']],
      ['d', []],
    ])
    expect(r.lineas[2]).toMatchObject({ precio: null, precioAnterior: 7 })
  })

  it('sin cambios → hayCambios false', () => {
    expect(comparar([linea('a', 1, 10)], [{ slug: 'a', precio: 10.001, disponible: 1 }]).hayCambios).toBe(false)
  })

  it('consulta la sucursal y los slugs, y convierte los números', async () => {
    const fn = vi.fn(async (..._a: unknown[]) => [{ slug: 'a', precio: '12.00', disponible: '3.000' }])
    const r = await validarCarrito(fn as unknown as Sql, { sucursal: SUCURSAL, lineas: [linea('a', 1, 12)] })
    expect(fn.mock.calls[0]!.slice(1)).toEqual([SUCURSAL, ['a']])
    expect(r).toEqual({ hayCambios: false, lineas: [{ slug: 'a', cantidad: 1, precio: 12, precioAnterior: 12, disponible: 3, cambios: [] }] })
  })

  it('con la BD caída → 503', async () => {
    const caido = (async () => {
      throw new Error('ECONNREFUSED')
    }) as unknown as Sql
    await expect(validarCarrito(caido, { sucursal: SUCURSAL, lineas: [linea('a')] })).rejects.toMatchObject({ statusCode: 503 })
  })
})
