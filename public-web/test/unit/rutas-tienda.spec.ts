import { describe, expect, it, vi } from 'vitest'

import type { Sql } from '../../server/utils/db'
import { catalogosFiscales } from '../../server/utils/sat'
import { categorias, sucursales, tienda, zonasEntrega } from '../../server/utils/tienda'

/** `sql` falso que responde, en orden, las filas de cada consulta. */
function sqlCon(...respuestas: unknown[][]) {
  const fn = vi.fn(async () => respuestas.shift() ?? [])
  return { sql: fn as unknown as Sql, fn }
}

const caido = (async () => {
  throw new Error('ECONNREFUSED')
}) as unknown as Sql

describe('rutas de lectura de la tienda (PUB-013)', () => {
  it('sucursales y categorías devuelven las filas de las vistas', async () => {
    const s = { id: 'a', abreviatura: 'CENTRO', nombre: 'Centro' }
    expect(await sucursales(sqlCon([s]).sql)).toEqual([s])
    const c = { slug: 'ramos', nombre: 'Ramos', orden: 1, mostrarEnMenu: true, productos: 3 }
    expect(await categorias(sqlCon([c]).sql)).toEqual([c])
  })

  it('la tienda junta su configuración y los métodos de pago activos', async () => {
    const { sql } = sqlCon(
      [{ tienda_abierta: false, mensaje_cerrada: 'Vacaciones', umbral: '5.000', whatsapp: '524771234567' }],
      [{ clave: 'efectivo_mostrador', nombre: 'Efectivo en mostrador', vencimientoMinutos: 1440 }],
    )
    expect(await tienda(sql)).toEqual({
      abierta: false,
      mensajeCerrada: 'Vacaciones',
      umbralPocasExistencias: 5,
      whatsappPedidos: '524771234567',
      metodosPago: [{ clave: 'efectivo_mostrador', nombre: 'Efectivo en mostrador', vencimientoMinutos: 1440 }],
    })
  })

  it('zonas de una sucursal inactiva o desconocida → 404', async () => {
    await expect(zonasEntrega(sqlCon([]).sql, '0193f7a2-0000-7000-8000-000000000001')).rejects.toMatchObject({ statusCode: 404 })
    await expect(zonasEntrega(sqlCon().sql, 'no-es-uuid')).rejects.toMatchObject({ statusCode: 404 })
  })

  it('zonas de una sucursal activa responde una lista', async () => {
    await expect(zonasEntrega(sqlCon([{ id: 'x' }]).sql, '0193f7a2-0000-7000-8000-000000000001')).resolves.toEqual([])
  })

  it('zonas con costo y compra mínima como números (PUB-026)', async () => {
    const { sql } = sqlCon([{ id: 'x' }], [{ id: 'z1', nombre: 'Centro', costo: '45.00', minimo_compra: '300.00' }])
    await expect(zonasEntrega(sql, '0193f7a2-0000-7000-8000-000000000001')).resolves.toEqual([
      { id: 'z1', nombre: 'Centro', costo: 45, minimoCompra: 300 },
    ])
  })

  it('con la BD caída responde 503 sin detalles internos', async () => {
    const error = await sucursales(caido).catch((e) => e)
    expect(error.statusCode).toBe(503)
    expect(JSON.stringify(error.data)).not.toContain('ECONNREFUSED')
  })
})

describe('GET /api/sat/fiscal (PUB-028)', () => {
  it('junta regímenes con sus usos y los usos de CFDI', async () => {
    const { sql } = sqlCon(
      [{ clave: '612', descripcion: 'Actividades Empresariales', aplica_fisica: true, aplica_moral: false, usos: ['G03'] }],
      [{ clave: 'G03', descripcion: 'Gastos en general', aplica_fisica: true, aplica_moral: true }],
    )
    expect(await catalogosFiscales(sql)).toEqual({
      regimenes: [{ clave: '612', descripcion: 'Actividades Empresariales', fisica: true, moral: false, usos: ['G03'] }],
      usos: [{ clave: 'G03', descripcion: 'Gastos en general', fisica: true, moral: true }],
    })
  })

  it('con la BD caída responde 503', async () => {
    await expect(catalogosFiscales(caido)).rejects.toMatchObject({ statusCode: 503 })
  })
})
