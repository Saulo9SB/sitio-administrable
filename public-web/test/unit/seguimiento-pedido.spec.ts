import { describe, expect, it, vi } from 'vitest'

import { esperaPago, formatearClabe, mensajeWhatsapp } from '../../app/utils/pedido'
import type { Sql } from '../../server/utils/db'
import { consultarPedido, formatearFolio } from '../../server/utils/pedido'

const TOKEN = 'a'.repeat(43)

function sqlCon(...respuestas: unknown[][]) {
  const fn = vi.fn(async () => respuestas.shift() ?? [])
  return { sql: fn as unknown as Sql, fn }
}

const fila = {
  folio: '42',
  created_at: new Date('2026-11-26T18:00:00Z'),
  cliente_nombre: 'Ana',
  lineas: [{ nombre: 'Martillo', sku: 'MAR-1', unidad: 'pza', precio: 150.5, cantidad: 2, subtotal: 301 }],
  subtotal: '301.00',
  envio: '0.00',
  total: '301.00',
  tipo_entrega: 'recoger',
  metodo_pago: 'spei',
  estado_pago: 'pendiente',
  estado_entrega: 'nuevo',
  expires_at: '2026-11-27T18:00:00Z',
  paid_at: null,
  instrucciones: { sucursal: { nombre: 'Centro' }, spei: { banco: 'BBVA', titular: 'Tienda SA', clabe: '012180001234567899' } },
}

describe('seguimiento del pedido (PUB-032)', () => {
  it('token mal formado → 404 sin consultar la BD', async () => {
    const { sql, fn } = sqlCon()
    for (const token of [undefined, '', 'corto', `${TOKEN}'; --`, 'x'.repeat(65)]) {
      await expect(consultarPedido(sql, token)).rejects.toMatchObject({ statusCode: 404 })
    }
    expect(fn).not.toHaveBeenCalled()
  })

  it('token desconocido → el mismo 404', async () => {
    const error = await consultarPedido(sqlCon([]).sql, TOKEN).catch((e) => e)
    expect(error.statusCode).toBe(404)
    expect(error.data).toEqual({ code: 'pedido_no_encontrado' })
  })

  it('convierte números y fechas y arma el folio visible', async () => {
    const p = await consultarPedido(sqlCon([fila]).sql, TOKEN)
    expect(p.folio).toBe('F-000042')
    expect(p.total).toBe(301)
    expect(p.creadoAt).toBe('2026-11-26T18:00:00.000Z')
    expect(p.expiraAt).toBe('2026-11-27T18:00:00.000Z')
    expect(p.pagadoAt).toBeNull()
    expect(p.lineas[0]).toMatchObject({ nombre: 'Martillo', cantidad: 2, subtotal: 301 })
    expect(p.instrucciones.spei?.clabe).toBe('012180001234567899')
  })

  it('con la BD caída responde 503 sin detalles internos', async () => {
    const caido = (async () => {
      throw new Error('ECONNREFUSED 10.0.0.1')
    }) as unknown as Sql
    const error = await consultarPedido(caido, TOKEN).catch((e) => e)
    expect(error.statusCode).toBe(503)
    expect(JSON.stringify(error.data)).not.toContain('ECONNREFUSED')
  })

  it('formatearFolio rellena a 6 dígitos', () => {
    expect(formatearFolio(7)).toBe('F-000007')
    expect(formatearFolio('1234567')).toBe('F-1234567')
  })
})

describe('página de seguimiento (PUB-033)', () => {
  it('las instrucciones de pago solo aplican a un pedido pendiente y vigente', () => {
    expect(esperaPago({ estadoPago: 'pendiente', estadoEntrega: 'nuevo' })).toBe(true)
    expect(esperaPago({ estadoPago: 'pagado', estadoEntrega: 'nuevo' })).toBe(false)
    expect(esperaPago({ estadoPago: 'pendiente', estadoEntrega: 'cancelado' })).toBe(false)
    expect(esperaPago({ estadoPago: 'vencido', estadoEntrega: 'nuevo' })).toBe(false)
  })

  it('la CLABE se agrupa para dictarla', () => {
    expect(formatearClabe('012180001234567899')).toBe('012 180 00123456789 9')
    expect(formatearClabe('123')).toBe('123')
  })

  it('el mensaje de WhatsApp lleva folio, nombre y total', () => {
    const m = mensajeWhatsapp({ folio: 'F-000042', clienteNombre: 'Ana', total: 301 })
    expect(m).toContain('F-000042')
    expect(m).toContain('Ana')
    expect(m).toMatch(/\$\s?301\.00/)
  })
})
