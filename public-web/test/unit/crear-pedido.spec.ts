import { describe, expect, it, vi } from 'vitest'

import type { Sql } from '../../server/utils/db'
import { crearPedido, leerPedido, mapearErrorPedido } from '../../server/utils/orden'

const SUCURSAL = '0193f7a2-0000-7000-8000-000000000001'
const ZONA = '0193f7a2-0000-7000-8000-0000000000aa'
const PRODUCTO = '0193f7a2-0000-7000-8000-0000000000bb'

const cuerpo = (c: Record<string, unknown> = {}) => ({
  sucursal: SUCURSAL,
  entrega: 'recoger',
  metodo: 'efectivo_mostrador',
  nombre: 'Ana López',
  telefono: '4771234567',
  lineas: [{ slug: 'martillo', cantidad: 2 }],
  turnstile: 'tok',
  ...c,
})

/** `sql` falso: responde en orden y guarda lo que recibió sql.json. */
function sqlFalso(...respuestas: (unknown[] | Error)[]) {
  const fn = vi.fn(async () => {
    const r = respuestas.shift()
    if (r instanceof Error) throw r
    return r ?? []
  }) as unknown as Sql & { json: (v: unknown) => unknown }
  const enviado: unknown[] = []
  fn.json = (v: unknown) => {
    enviado.push(v)
    return v
  }
  return { sql: fn as Sql, enviado }
}

const errorPg = (constraint_name: string, message = 'msg') => Object.assign(new Error(message), { code: '23514', constraint_name })

describe('POST /api/orders: forma del cuerpo (PUB-030)', () => {
  it('acepta un pedido de mostrador y descarta zona y dirección', () => {
    const p = leerPedido(cuerpo({ zona: ZONA, direccion: { calle: 'x' }, sucursal: SUCURSAL.toUpperCase() }))
    expect(p).toMatchObject({ sucursal: SUCURSAL, entrega: 'recoger', zona: null, direccion: null, factura: false })
  })

  it('a domicilio conserva zona y dirección', () => {
    const p = leerPedido(cuerpo({ entrega: 'domicilio', zona: ZONA, direccion: { calle: ' Madero ', cp: '37000' } }))
    expect(p.zona).toBe(ZONA)
    expect(p.direccion).toEqual({ calle: 'Madero', cp: '37000' })
  })

  it.each([
    [null],
    [cuerpo({ sucursal: 'centro' })],
    [cuerpo({ entrega: 'dron' })],
    [cuerpo({ entrega: 'domicilio', zona: 'x' })],
    [cuerpo({ metodo: 'bitcoin' })],
    [cuerpo({ lineas: [] })],
    [cuerpo({ lineas: [{ slug: '../x', cantidad: 1 }] })],
    [cuerpo({ lineas: [{ slug: 'a', cantidad: '1' }] })],
    [cuerpo({ lineas: [{ slug: 'a', cantidad: 1 }, { slug: 'a', cantidad: 2 }] })],
    [cuerpo({ turnstile: '' })],
    [cuerpo({ nombre: 'x'.repeat(151) })],
    [cuerpo({ entrega: 'domicilio', zona: ZONA, direccion: { calle: { anidado: true } } })],
  ])('cuerpo inválido %# → 400', (c) => {
    expect(() => leerPedido(c)).toThrowError(expect.objectContaining({ statusCode: 400 }))
  })

  it('no acepta precios ni totales del navegador', () => {
    const p = leerPedido(cuerpo({ total: 1, lineas: [{ slug: 'martillo', cantidad: 2, precio: 0.01 }] }))
    expect(p).not.toHaveProperty('total')
    expect(p.lineas).toEqual([{ slug: 'martillo', cantidad: 2 }])
  })
})

describe('POST /api/orders: errores de fn_crear_pedido (PUB-030)', () => {
  it.each([
    ['tienda_cerrada', 'tienda_cerrada'],
    ['STOCK_INSUFICIENTE', 'stock_insuficiente'],
    ['LIMITE_TELEFONO', 'limite_pedidos'],
    ['MINIMO_NO_ALCANZADO', 'minimo_no_alcanzado'],
    ['zona_sucursal', 'zona_invalida'],
    ['RFC_INVALIDO', 'datos_invalidos'],
  ])('%s → 409 %s', (constraint, codigo) => {
    expect(mapearErrorPedido(errorPg(constraint))).toMatchObject({ statusCode: 409, data: { code: codigo } })
  })

  it('cualquier otra falla → 503 sin detalles internos', () => {
    const e = mapearErrorPedido(new Error('ECONNREFUSED 10.0.0.1'))
    expect(e.statusCode).toBe(503)
    expect(JSON.stringify(e.data)).not.toContain('ECONNREFUSED')
    expect(mapearErrorPedido(errorPg('otra_cosa')).statusCode).toBe(503)
  })
})

describe('POST /api/orders: creación (PUB-030)', () => {
  it('cambia slugs por ids y devuelve folio, token y total de la función', async () => {
    const { sql, enviado } = sqlFalso([{ id: PRODUCTO, slug: 'martillo' }], [{ folio: '123', token: 't'.repeat(32), total: '240.00' }])
    const r = await crearPedido(sql, leerPedido(cuerpo()))
    expect(r).toEqual({ folio: '123', token: 't'.repeat(32), total: 240, urlPago: null })
    expect(enviado[0]).toMatchObject({ sucursal: SUCURSAL, metodo: 'efectivo_mostrador', lineas: [{ producto: PRODUCTO, cantidad: 2 }] })
    expect(enviado[0]).not.toHaveProperty('turnstile')
  })

  it('producto que ya no está publicado → 409 sin llamar a la función', async () => {
    const { sql, enviado } = sqlFalso([])
    await expect(crearPedido(sql, leerPedido(cuerpo()))).rejects.toMatchObject({
      statusCode: 409,
      data: { code: 'producto_no_disponible', slug: 'martillo' },
    })
    expect(enviado).toEqual([])
  })

  it('la regla de la BD llega como 409 con su código', async () => {
    const { sql } = sqlFalso([{ id: PRODUCTO, slug: 'martillo' }], errorPg('STOCK_INSUFICIENTE', 'Disponible insuficiente'))
    await expect(crearPedido(sql, leerPedido(cuerpo()))).rejects.toMatchObject({
      statusCode: 409,
      data: { code: 'stock_insuficiente', mensaje: 'Disponible insuficiente' },
    })
  })
})
