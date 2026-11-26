// @vitest-environment jsdom
import { mount, RouterLinkStub } from '@vue/test-utils'
import { beforeEach, describe, expect, it } from 'vitest'

import AvisoTienda from '../../app/components/AvisoTienda.vue'
import FiltrosCatalogo from '../../app/components/FiltrosCatalogo.vue'
import TarjetaProducto from '../../app/components/TarjetaProducto.vue'
import {
  agregar,
  aplicarValidacion,
  cambiarCantidad,
  CLAVE_CARRITO,
  desdeTexto,
  guardarCarrito,
  leerCarrito,
  paraSucursal,
  productosEnCarrito,
  quitar,
  subtotal,
  vaciar,
  type Carrito,
  type LineaCarrito,
} from '../../app/utils/carrito'
import {
  estadoExistencia,
  filtrosDesdeRuta,
  formatearPrecio,
  hayFiltros,
  rutaDesdeFiltros,
  type ProductoResumen,
} from '../../app/utils/catalogo'

const PIEZA = { abreviatura: 'pza', decimales: 0, cantidadMinima: 1, incremento: 1 }
const METRO = { abreviatura: 'm', decimales: 1, cantidadMinima: 0.5, incremento: 0.5 }
const linea = (slug: string, cantidad: number, precio = 10, unidad = PIEZA): LineaCarrito => ({
  slug, nombre: slug, precio, unidad, cantidad, imagen: null,
})
const vacio = (): Carrito => ({ sucursalId: 'c', lineas: [] })

describe('carrito (PUB-022)', () => {
  beforeEach(() => localStorage.clear())

  it('agregar suma si el producto ya estaba, sin errores de punto flotante', () => {
    let c = agregar(vacio(), linea('cable', 0.1, 5, METRO))
    c = agregar(c, linea('cable', 0.2, 5, METRO))
    expect(c.lineas).toHaveLength(1)
    expect(c.lineas[0]!.cantidad).toBe(0.3)
  })

  it('cambiar, quitar y vaciar; cantidad 0 quita la línea', () => {
    let c = agregar(agregar(vacio(), linea('a', 1)), linea('b', 2))
    c = cambiarCantidad(c, 'a', 3)
    expect(c.lineas.find((l) => l.slug === 'a')!.cantidad).toBe(3)
    expect(cambiarCantidad(c, 'a', 0).lineas.map((l) => l.slug)).toEqual(['b'])
    expect(quitar(c, 'b').lineas.map((l) => l.slug)).toEqual(['a'])
    expect(vaciar(c).lineas).toEqual([])
  })

  it('contador y subtotal', () => {
    const c = agregar(agregar(vacio(), linea('a', 3, 19.99)), linea('b', 1, 0.01))
    expect(productosEnCarrito(c)).toBe(2)
    expect(subtotal(c)).toBe(59.98)
  })

  it('cambiar de sucursal vacía el carrito y lo avisa; la primera vez solo lo ata', () => {
    expect(paraSucursal({ sucursalId: null, lineas: [linea('a', 1)] }, 'c')).toMatchObject({ vaciado: false, carrito: { sucursalId: 'c' } })
    const r = paraSucursal({ sucursalId: 'c', lineas: [linea('a', 1)] }, 'n')
    expect(r.vaciado).toBe(true)
    expect(r.carrito).toEqual({ sucursalId: 'n', lineas: [] })
    expect(paraSucursal(vacio(), 'c').vaciado).toBe(false)
  })

  it('se guarda y se recupera de localStorage', () => {
    const c = agregar(vacio(), linea('a', 2))
    expect(guardarCarrito(c)).toBe(true)
    expect(JSON.parse(localStorage.getItem(CLAVE_CARRITO)!).lineas[0].slug).toBe('a')
    expect(leerCarrito()).toEqual(c)
  })

  it('datos corruptos se descartan sin romper', () => {
    expect(desdeTexto('{no es json')).toEqual({ sucursalId: null, lineas: [] })
    expect(desdeTexto(JSON.stringify({ sucursalId: 1, lineas: [{ slug: 'x' }, linea('ok', 1)] })).lineas.map((l) => l.slug)).toEqual(['ok'])
  })

  it('localStorage no disponible → carrito en memoria, sin excepciones', () => {
    const roto = {
      getItem: () => {
        throw new Error('SecurityError')
      },
      setItem: () => {
        throw new Error('QuotaExceededError')
      },
    }
    expect(guardarCarrito(agregar(vacio(), linea('a', 1)), roto)).toBe(false)
    expect(leerCarrito(roto)).toEqual({ sucursalId: null, lineas: [] })
    expect(guardarCarrito(vacio(), null)).toBe(false)
  })
})

const PRODUCTO: ProductoResumen = {
  slug: 'martillo', nombre: 'Martillo', descripcionCorta: null, precio: 189.5, unidad: PIEZA, disponible: 3,
  imagen: { key: 'productos/martillo', alt: 'Martillo de uña', width: 800, height: 800 }, categorias: [], marcas: [],
}

describe('catálogo (PUB-018)', () => {
  it('los filtros se leen de la URL y vuelven a ella sin vacíos', () => {
    const f = filtrosDesdeRuta({ q: ' uña ', categoria: 'herramienta', orden: 'precio_asc', pagina: '3' })
    expect(f).toEqual({ q: 'uña', categoria: 'herramienta', marca: '', orden: 'precio_asc' })
    expect(rutaDesdeFiltros(f)).toEqual({ q: 'uña', categoria: 'herramienta', orden: 'precio_asc' })
    expect(filtrosDesdeRuta({ orden: 'popularidad' }).orden).toBe('')
    expect(hayFiltros(filtrosDesdeRuta({ orden: 'nombre' }))).toBe(false)
    expect(hayFiltros(filtrosDesdeRuta({ marca: 'truper' }))).toBe(true)
  })

  it('estado de existencia: agotado bajo el mínimo, últimas en el umbral', () => {
    expect(estadoExistencia({ disponible: 0.4, unidad: METRO }, 5)).toBe('agotado')
    expect(estadoExistencia({ disponible: 3, unidad: PIEZA }, 5)).toBe('pocas')
    expect(estadoExistencia({ disponible: 30, unidad: PIEZA }, 5)).toBe('disponible')
    expect(estadoExistencia({ disponible: 3, unidad: PIEZA }, 0)).toBe('disponible')
  })

  it('precio en pesos mexicanos', () => {
    expect(formatearPrecio(1189.5)).toBe('$1,189.50')
  })

  it('la tarjeta enlaza a la ficha, muestra precio por unidad y "Últimas N" (PUB-019)', async () => {
    const w = mount(TarjetaProducto, {
      props: { producto: PRODUCTO, origen: 'https://img.test', umbral: 5 },
      global: { stubs: { NuxtLink: RouterLinkStub } },
    })
    expect(w.getComponent(RouterLinkStub).props('to')).toBe('/productos/martillo')
    expect(w.get('h2').text()).toBe('Martillo')
    expect(w.get('[data-testid="precio"]').text()).toBe('$189.50 / pza')
    expect(w.get('[data-testid="estado"]').text()).toBe('Últimas 3 pza')
    expect(w.get('img').attributes('alt')).toBe('Martillo de uña')
    await w.get('[data-testid="agregar"]').trigger('click')
    expect(w.emitted('agregar')![0]![0]).toMatchObject({ slug: 'martillo' })
  })

  it('agotado deshabilita "Agregar"; sin foto muestra un recuadro', () => {
    const w = mount(TarjetaProducto, {
      props: { producto: { ...PRODUCTO, precio: 18.5, unidad: METRO, disponible: 0.4, imagen: null }, origen: 'https://img.test', umbral: 5 },
      global: { stubs: { NuxtLink: RouterLinkStub } },
    })
    expect(w.get('[data-testid="precio"]').text()).toBe('$18.50 / m')
    expect(w.get('[data-testid="estado"]').text()).toBe('Agotado')
    expect(w.get('[data-testid="agregar"]').attributes('disabled')).toBeDefined()
    expect(w.find('img').exists()).toBe(false)
    expect(w.find('[data-testid="sin-imagen"]').exists()).toBe(true)
  })

  it('los filtros emiten al cambiar la categoría y al buscar', async () => {
    const w = mount(FiltrosCatalogo, {
      props: {
        filtros: { q: '', categoria: '', marca: '', orden: '' },
        categorias: [{ slug: 'ramos', nombre: 'Ramos' }],
        marcas: [],
      },
    })
    expect(w.find('[data-testid="filtro-marca"]').exists()).toBe(false)
    await w.get('[data-testid="filtro-categoria"]').setValue('ramos')
    expect(w.emitted('cambiar')!.at(-1)![0]).toMatchObject({ categoria: 'ramos' })
    await w.get('#filtro-q').setValue('rosas')
    await w.get('form').trigger('submit')
    expect(w.emitted('cambiar')!.at(-1)![0]).toMatchObject({ q: 'rosas', categoria: 'ramos' })
  })
})

describe('encabezado con sucursal y tienda (PUB-017)', () => {
  it('muestra la sucursal con "Cambiar" y el aviso de tienda cerrada con su mensaje', async () => {
    const w = mount(AvisoTienda, {
      props: { sucursal: 'Centro', puedeCambiar: true, abierta: false, mensajeCerrada: 'Volvemos el lunes' },
    })
    expect(w.get('[data-testid="sucursal-encabezado"]').text()).toContain('Centro')
    expect(w.get('[data-testid="tienda-cerrada"]').text()).toContain('Volvemos el lunes')
    await w.get('button').trigger('click')
    expect(w.emitted('cambiar')).toHaveLength(1)
  })

  it('abierta y con una sola sucursal: sin aviso y sin "Cambiar"', () => {
    const w = mount(AvisoTienda, { props: { sucursal: 'Centro', puedeCambiar: false, abierta: true, mensajeCerrada: null } })
    expect(w.find('[data-testid="tienda-cerrada"]').exists()).toBe(false)
    expect(w.find('button').exists()).toBe(false)
  })
})

describe('revisión del carrito en el cliente (PUB-023)', () => {
  it('actualiza precios, explica los cambios y conserva las líneas', () => {
    const c: Carrito = { sucursalId: 'c', lineas: [linea('a', 2, 10), linea('b', 5, 3), linea('c', 1, 7)] }
    const r = aplicarValidacion(c, [
      { slug: 'a', cantidad: 2, precio: 12, precioAnterior: 10, disponible: 10, cambios: ['precio'] },
      { slug: 'b', cantidad: 5, precio: 3, precioAnterior: 3, disponible: 2, cambios: ['disponible'] },
      { slug: 'c', cantidad: 1, precio: null, precioAnterior: 7, disponible: 0, cambios: ['no_disponible'] },
    ])
    expect(r.carrito.lineas.map((l) => [l.slug, l.precio, l.cantidad])).toEqual([['a', 12, 2], ['b', 3, 5], ['c', 7, 1]])
    expect(r.mensajes).toEqual([
      'El precio de a cambió de $10.00 a $12.00.',
      'De b solo hay 2 pza en esta sucursal.',
      'c ya no está disponible.',
    ])
    expect(r.noDisponibles).toEqual(['c'])
  })
})
