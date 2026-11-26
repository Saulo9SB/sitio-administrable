// @vitest-environment jsdom
import { mount, RouterLinkStub } from '@vue/test-utils'
import { beforeEach, describe, expect, it } from 'vitest'

import BarraCategorias from '../../app/components/BarraCategorias.vue'
import SelectorSucursal from '../../app/components/SelectorSucursal.vue'
import { categoriasDelMenu, dividirMenu, type CategoriaMenu } from '../../app/utils/menu'
import {
  CLAVE_SUCURSAL,
  guardarSucursal,
  leerSucursalGuardada,
  resolverSucursal,
  type SucursalOpcion,
} from '../../app/utils/sucursal'

const CENTRO: SucursalOpcion = { id: 'c', abreviatura: 'CENTRO', nombre: 'Centro', direccion: 'Av. Juárez 1' }
const NORTE: SucursalOpcion = { id: 'n', abreviatura: 'NORTE', nombre: 'Norte' }

describe('selector de sucursal (PUB-016)', () => {
  beforeEach(() => localStorage.clear())

  it('con una sola sucursal se usa sin preguntar', () => {
    expect(resolverSucursal([CENTRO], null)).toEqual({ sucursal: CENTRO, pedir: false })
  })

  it('con varias se pide, salvo que la guardada siga activa', () => {
    expect(resolverSucursal([CENTRO, NORTE], null)).toEqual({ sucursal: null, pedir: true })
    expect(resolverSucursal([CENTRO, NORTE], 'n')).toEqual({ sucursal: NORTE, pedir: false })
  })

  it('una sucursal guardada que ya no está activa vuelve a pedir la selección', () => {
    expect(resolverSucursal([CENTRO, NORTE], 'cerrada')).toEqual({ sucursal: null, pedir: true })
  })

  it('sin sucursales no hay nada que elegir', () => {
    expect(resolverSucursal([], 'c')).toEqual({ sucursal: null, pedir: false })
  })

  it('la elección se guarda en localStorage y se borra', () => {
    guardarSucursal('n')
    expect(localStorage.getItem(CLAVE_SUCURSAL)).toBe('n')
    expect(leerSucursalGuardada()).toBe('n')
    guardarSucursal(null)
    expect(leerSucursalGuardada()).toBeNull()
  })

  it('sin almacenamiento disponible (modo privado) no truena', () => {
    const roto = {
      getItem: () => {
        throw new Error('SecurityError')
      },
      setItem: () => {
        throw new Error('QuotaExceeded')
      },
      removeItem: () => {},
    }
    expect(leerSucursalGuardada(roto)).toBeNull()
    expect(() => guardarSucursal('c', roto)).not.toThrow()
  })

  it('el componente lista las sucursales y emite la elegida', async () => {
    const w = mount(SelectorSucursal, { props: { sucursales: [CENTRO, NORTE], actual: 'n' } })
    expect(w.get('h2').text()).toContain('sucursal')
    expect(w.get('[data-testid="sucursal-NORTE"]').attributes('aria-pressed')).toBe('true')
    expect(w.text()).toContain('Av. Juárez 1')
    await w.get('[data-testid="sucursal-CENTRO"]').trigger('click')
    expect(w.emitted('elegir')).toEqual([['c']])
  })
})

const cat = (i: number): CategoriaMenu => ({ nombre: `Cat ${i}`, slug: `cat-${i}` })

describe('menú de categorías (PUB-038)', () => {
  it('solo las marcadas para el menú, en su orden', () => {
    expect(
      categoriasDelMenu([
        { nombre: 'Ramos', slug: 'ramos', orden: 2, mostrarEnMenu: true, productos: 1 },
        { nombre: 'Oculta', slug: 'oculta', orden: 0, mostrarEnMenu: false, productos: 1 },
        { nombre: 'Arreglos', slug: 'arreglos', orden: 1, mostrarEnMenu: true, productos: 0 },
      ]),
    ).toEqual([
      { nombre: 'Arreglos', slug: 'arreglos' },
      { nombre: 'Ramos', slug: 'ramos' },
    ])
  })

  it('una respuesta inesperada da lista vacía (el menú queda con Inicio y Productos)', () => {
    expect(categoriasDelMenu(null)).toEqual([])
    expect(categoriasDelMenu({ error: 'x' })).toEqual([])
  })

  it('las que no caben van a "Más"; si sobra una sola, se muestra', () => {
    const nueve = Array.from({ length: 9 }, (_, i) => cat(i))
    expect(dividirMenu(nueve).mas).toEqual([])
    const doce = Array.from({ length: 12 }, (_, i) => cat(i))
    expect(dividirMenu(doce).visibles).toHaveLength(8)
    expect(dividirMenu(doce).mas).toHaveLength(4)
  })

  it('cada una enlaza a /productos?categoria= y la activa lleva aria-current', () => {
    const w = mount(BarraCategorias, {
      props: { categorias: [cat(1), cat(2)], activa: 'cat-2' },
      global: { stubs: { NuxtLink: RouterLinkStub } },
    })
    const enlaces = w.findAllComponents(RouterLinkStub)
    expect(enlaces.map((e) => e.props('to'))).toEqual([
      { path: '/productos', query: { categoria: 'cat-1' } },
      { path: '/productos', query: { categoria: 'cat-2' } },
    ])
    expect(enlaces[1]!.attributes('aria-current')).toBe('page')
    expect(enlaces[0]!.attributes('aria-current')).toBeUndefined()
    expect(w.get('nav').attributes('aria-label')).toBe('Categorías')
    expect(w.find('[data-testid="categorias-mas"]').exists()).toBe(false)
  })

  it('con muchas, "Más" se marca si la activa está dentro', () => {
    const w = mount(BarraCategorias, {
      props: { categorias: Array.from({ length: 12 }, (_, i) => cat(i)), activa: 'cat-11' },
      global: { stubs: { NuxtLink: RouterLinkStub } },
    })
    expect(w.get('[data-testid="categorias-mas"]').classes()).toContain('activa')
  })
})
