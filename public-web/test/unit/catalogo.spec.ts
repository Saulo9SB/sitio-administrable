import { describe, expect, it, vi } from 'vitest'

import type { Sql } from '../../server/utils/db'
import { parametrosCatalogo, POR_PAGINA, producto, productos } from '../../server/utils/catalogo'

function sqlCon(...respuestas: unknown[][]) {
  const fn = vi.fn(async (..._args: unknown[]) => respuestas.shift() ?? [])
  return { sql: fn as unknown as Sql, fn }
}

const SUCURSAL = '0193f7a2-0000-7000-8000-000000000001'

const FILA = {
  slug: 'martillo',
  nombre: 'Martillo',
  descripcion_corta: 'De uña',
  precio: '189.00',
  unidad_abreviatura: 'pza',
  unidad_decimales: 0,
  unidad_cantidad_minima: '1.000',
  unidad_incremento: '1.000',
  disponible: '7.000',
  imagen: { key: 'productos/martillo', alt: 'Martillo', width: 800, height: 600 },
  categorias: [{ slug: 'herramienta', nombre: 'Herramienta' }],
  marcas: [],
  total: '31',
}

describe('parámetros de /api/products (PUB-014)', () => {
  it('sin nada: página 1 por nombre; con búsqueda, por relevancia', () => {
    expect(parametrosCatalogo({})).toEqual({
      sucursal: null, q: null, categoria: null, marca: null, orden: 'nombre', pagina: 1,
    })
    expect(parametrosCatalogo({ q: ' Uña ' }).orden).toBe('relevancia')
    expect(parametrosCatalogo({ q: 'x', orden: 'precio_desc', pagina: '3', categoria: 'Ramos-Finos' })).toMatchObject({
      orden: 'precio_desc', pagina: 3, categoria: 'ramos-finos',
    })
  })

  it.each([
    [{ pagina: '-1' }, 'pagina'],
    [{ pagina: '0' }, 'pagina'],
    [{ pagina: '1.5' }, 'pagina'],
    [{ orden: 'popularidad' }, 'orden'],
    [{ sucursal: 'centro' }, 'sucursal'],
    [{ categoria: "a'; drop" }, 'categoria'],
  ])('%o → 400 en %s', (query, campo) => {
    try {
      parametrosCatalogo(query)
      expect.unreachable()
    } catch (e) {
      expect(e).toMatchObject({ statusCode: 400, data: { campo } })
    }
  })

  it('el término se recorta a 100 caracteres', () => {
    expect(parametrosCatalogo({ q: 'a'.repeat(300) }).q).toHaveLength(100)
  })
})

describe('listado y ficha (PUB-014/PUB-015)', () => {
  it('pide 24 por página con el desplazamiento correcto y convierte los números', async () => {
    const { sql, fn } = sqlCon([FILA])
    const r = await productos(sql, parametrosCatalogo({ pagina: '2', sucursal: SUCURSAL }))
    expect(fn.mock.calls[0]!.slice(1)).toEqual([null, null, null, SUCURSAL, 'nombre', POR_PAGINA, POR_PAGINA])
    expect(r.total).toBe(31)
    expect(r.porPagina).toBe(24)
    expect(r.productos[0]).toMatchObject({
      slug: 'martillo', precio: 189, disponible: 7, unidad: { abreviatura: 'pza', decimales: 0, cantidadMinima: 1, incremento: 1 },
    })
  })

  it('sin coincidencias: lista vacía y total 0', async () => {
    expect(await productos(sqlCon([]).sql, parametrosCatalogo({ q: 'nada' }))).toMatchObject({ productos: [], total: 0 })
  })

  it('ficha: hasta 5 fotos y descripción completa', async () => {
    const imagenes = Array.from({ length: 6 }, (_, i) => ({ key: `k${i}`, alt: 'a', width: 1, height: 1 }))
    const { sql } = sqlCon([{ ...FILA, descripcion: 'Completa', unidad_nombre: 'Pieza', unidad_nombre_plural: 'Piezas', imagenes }])
    const p = await producto(sql, 'martillo', SUCURSAL)
    expect(p.imagenes).toHaveLength(5)
    expect(p).toMatchObject({ descripcion: 'Completa', unidadNombre: 'Pieza', disponible: 7 })
  })

  it('producto no publicado (o inexistente) o slug inválido → 404', async () => {
    await expect(producto(sqlCon([]).sql, 'borrador', null)).rejects.toMatchObject({ statusCode: 404 })
    await expect(producto(sqlCon().sql, '../etc', null)).rejects.toMatchObject({ statusCode: 404 })
  })

  it('con la BD caída → 503 sin detalles', async () => {
    const caido = (async () => {
      throw new Error('ECONNREFUSED 10.0.0.1')
    }) as unknown as Sql
    const e = await productos(caido, parametrosCatalogo({})).catch((x) => x)
    expect(e.statusCode).toBe(503)
    expect(JSON.stringify(e.data)).not.toContain('10.0.0.1')
  })
})
