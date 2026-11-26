// @vitest-environment jsdom
import { mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'

import DialogoCambioSucursal from '../../app/components/DialogoCambioSucursal.vue'
import GaleriaProducto from '../../app/components/GaleriaProducto.vue'
import { conservarCompatibles, type Carrito, type LineaCarrito } from '../../app/utils/carrito'
import { descripcionSeo } from '../../app/utils/catalogo'
import type { Sql } from '../../server/utils/db'
import { codigoPostal } from '../../server/utils/cp'

const PIEZA = { abreviatura: 'pza', decimales: 0, cantidadMinima: 1, incremento: 1 }
const linea = (slug: string, cantidad: number, precio = 10): LineaCarrito => ({
  slug, nombre: slug.toUpperCase(), precio, unidad: PIEZA, cantidad, imagen: null,
})

describe('GET /api/cp/{cp} (PUB-034)', () => {
  it('devuelve municipio, estado y colonias', async () => {
    const fn = vi.fn(async (..._a: unknown[]) => [
      { asentamiento: 'Barrio Arriba', tipo_asentamiento: 'Barrio', municipio: 'León', estado: 'Guanajuato', ciudad: 'León de los Aldama' },
      { asentamiento: 'Centro', tipo_asentamiento: 'Colonia', municipio: 'León', estado: 'Guanajuato', ciudad: 'León de los Aldama' },
    ])
    expect(await codigoPostal(fn as unknown as Sql, '37000')).toEqual({
      cp: '37000', municipio: 'León', estado: 'Guanajuato', ciudad: 'León de los Aldama',
      colonias: [{ nombre: 'Barrio Arriba', tipo: 'Barrio' }, { nombre: 'Centro', tipo: 'Colonia' }],
    })
    expect(fn.mock.calls[0]!.slice(1)).toEqual(['37000'])
  })

  it.each(['3700', '370001', 'abcde', undefined])('formato inválido %s → 400 sin consultar', async (cp) => {
    const fn = vi.fn()
    await expect(codigoPostal(fn as unknown as Sql, cp)).rejects.toMatchObject({ statusCode: 400 })
    expect(fn).not.toHaveBeenCalled()
  })

  it('CP que no está en el catálogo → 404; BD caída → 503', async () => {
    await expect(codigoPostal((async () => []) as unknown as Sql, '99999')).rejects.toMatchObject({ statusCode: 404 })
    const caido = (async () => {
      throw new Error('ECONNREFUSED')
    }) as unknown as Sql
    await expect(codigoPostal(caido, '37000')).rejects.toMatchObject({ statusCode: 503 })
  })
})

describe('ficha de producto (PUB-020)', () => {
  const IMAGENES = [
    { key: 'productos/a', alt: 'Martillo de frente', width: 800, height: 800 },
    { key: 'productos/b', alt: 'Martillo de lado', width: 800, height: 800 },
  ]

  it('la galería muestra la primera foto y cambia con las miniaturas', async () => {
    const w = mount(GaleriaProducto, { props: { imagenes: IMAGENES, origen: 'https://img.test', nombre: 'Martillo' } })
    expect(w.get('.galeria__principal img').attributes('alt')).toBe('Martillo de frente')
    expect(w.get('.galeria__principal img').attributes('loading')).toBe('eager')
    await w.get('[data-testid="miniatura-1"]').trigger('click')
    expect(w.get('.galeria__principal img').attributes('alt')).toBe('Martillo de lado')
    expect(w.get('[data-testid="miniatura-1"]').attributes('aria-pressed')).toBe('true')
  })

  it('sin fotos muestra el recuadro', () => {
    const w = mount(GaleriaProducto, { props: { imagenes: [], origen: 'https://img.test', nombre: 'Martillo' } })
    expect(w.get('[data-testid="sin-foto"]').text()).toContain('Martillo aún no tiene foto')
  })

  it('descripción para Open Graph: la corta, o la larga recortada a 160', () => {
    expect(descripcionSeo({ nombre: 'X', descripcionCorta: 'De uña', descripcion: 'Larga' })).toBe('De uña')
    const larga = descripcionSeo({ nombre: 'X', descripcionCorta: null, descripcion: 'palabra '.repeat(40) })
    expect(larga.length).toBeLessThanOrEqual(160)
    expect(larga.endsWith('…')).toBe(true)
  })
})

describe('cambio de sucursal con carrito (PUB-024)', () => {
  it('conservar compatibles deja lo que la nueva sucursal surte completo y dice qué se quitó', () => {
    const c: Carrito = { sucursalId: 'centro', lineas: [linea('a', 2), linea('b', 5), linea('c', 1)] }
    const r = conservarCompatibles(c, 'norte', [
      { slug: 'a', cantidad: 2, precio: 12, precioAnterior: 10, disponible: 9, cambios: ['precio'] },
      { slug: 'b', cantidad: 5, precio: 10, precioAnterior: 10, disponible: 3, cambios: ['disponible'] },
      { slug: 'c', cantidad: 1, precio: null, precioAnterior: 10, disponible: 0, cambios: ['no_disponible'] },
    ])
    expect(r.carrito).toEqual({ sucursalId: 'norte', lineas: [{ ...linea('a', 2), precio: 12 }] })
    expect(r.quitadas).toEqual(['B', 'C'])
  })

  it('el diálogo ofrece conservar, vaciar o cancelar; Escape cancela', async () => {
    const w = mount(DialogoCambioSucursal, { props: { abierto: true, sucursal: 'Norte', productos: 3 } })
    expect(w.get('h2').text()).toBe('¿Cambiar a Norte?')
    expect(w.text()).toContain('3 productos')
    await w.get('[data-testid="conservar"]').trigger('click')
    await w.get('[data-testid="vaciar"]').trigger('click')
    await w.get('[data-testid="cancelar"]').trigger('click')
    await w.get('dialog').trigger('cancel')
    expect(w.emitted('conservar')).toHaveLength(1)
    expect(w.emitted('vaciar')).toHaveLength(1)
    expect(w.emitted('cancelar')).toHaveLength(2)
  })

  it('mientras revisa, los botones se deshabilitan', () => {
    const w = mount(DialogoCambioSucursal, { props: { abierto: true, sucursal: 'Norte', productos: 1, trabajando: true } })
    expect(w.get('[data-testid="conservar"]').text()).toBe('Revisando…')
    expect(w.findAll('button').every((b) => b.attributes('disabled') !== undefined)).toBe(true)
  })
})
