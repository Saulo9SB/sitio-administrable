import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import ClientesView from '../ClientesView.vue'

const apiMock =
  vi.fn<(ruta: string, opciones?: { method?: string; body?: unknown }) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (ruta: string, opciones?: { method?: string; body?: unknown }) => apiMock(ruta, opciones),
}))
vi.mock('@primeuix/themes', async (original) => ({
  ...(await original<typeof import('@primeuix/themes')>()),
  updatePreset: vi.fn<() => void>(),
}))

// jsdom no trae matchMedia (lo usan algunos componentes de PrimeVue).
window.matchMedia ??= ((query: string) => ({
  matches: false,
  media: query,
  onchange: null,
  addListener: () => {},
  removeListener: () => {},
  addEventListener: () => {},
  removeEventListener: () => {},
  dispatchEvent: () => false,
})) as unknown as typeof window.matchMedia
// Ni ResizeObserver (lo usan las pestañas de PrimeVue).
globalThis.ResizeObserver ??= class {
  observe() {}
  unobserve() {}
  disconnect() {}
} as unknown as typeof ResizeObserver

const modificado = { updatedAt: '2026-11-25T00:00:00Z', updatedBy: 'admin' }
const RESUMENES = [
  {
    id: 'c1',
    telefono: '4771234567',
    nombre: 'Juan Pérez',
    esGenerico: false,
    rfc: 'CMA1902148X3',
    razonSocial: 'CONSTRUCTORA MARTINEZ',
    tipoVentaClave: 'CONTADO',
    tipoVentaNombre: 'Contado',
    activo: true,
    datosPorRevisar: true,
    updatedAt: '2026-11-25T00:00:00Z',
  },
  {
    id: 'c2',
    telefono: '4777654321',
    nombre: 'Público en general',
    esGenerico: true,
    rfc: null,
    razonSocial: null,
    tipoVentaClave: 'CONTADO',
    tipoVentaNombre: 'Contado',
    activo: true,
    datosPorRevisar: false,
    updatedAt: '2026-11-25T00:00:00Z',
  },
]
const DETALLE = {
  id: 'c1',
  telefono: '4771234567',
  nombre: 'Juan Pérez',
  esGenerico: false,
  tipoVentaId: 'tv1',
  tipoPersona: 'moral',
  rfc: 'CMA1902148X3',
  razonSocial: 'CONSTRUCTORA MARTINEZ',
  regimenCapitalId: null,
  regimenFiscal: '601',
  usoCfdi: 'G03',
  calle: 'Av. Hidalgo',
  noExterior: '1520',
  noInterior: null,
  colonia: 'Centro',
  ciudad: 'León',
  estado: 'Guanajuato',
  codigoPostal: '37000',
  pais: 'MEX',
  activo: true,
  datosPorRevisar: true,
  contactos: [],
  modificado,
}

function responderCon(
  extra: (ruta: string, opciones?: { method?: string }) => unknown = () => undefined,
) {
  apiMock.mockImplementation(async (ruta, opciones) => {
    const propia = extra(ruta, opciones)
    if (propia instanceof Error) throw propia
    if (propia !== undefined) return propia
    if (ruta === '/sale-types')
      return [{ id: 'tv1', clave: 'CONTADO', nombre: 'Contado', activo: true, porOmision: true }]
    if (ruta.startsWith('/customers?'))
      return { items: RESUMENES, total: 2, numeroPagina: 1, tamano: 25 }
    if (ruta === '/customers/c1') return DETALLE
    if (ruta.startsWith('/catalogos/regimen-capital')) return []
    if (ruta.startsWith('/catalogos/sat/regimen-fiscal'))
      return [{ clave: '601', descripcion: 'General de Ley Personas Morales' }]
    if (ruta.startsWith('/catalogos/sat/uso-cfdi'))
      return [{ clave: 'G03', descripcion: 'Gastos en general' }]
    return {}
  })
}

async function montar() {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/', component: ClientesView }],
  })
  await router.push('/')
  const wrapper = mount(RouterView, {
    attachTo: document.body,
    global: { plugins: [[PrimeVue, primeVueOptions], router] },
  })
  await flushPromises()
  return wrapper
}

const en = <T extends Element = HTMLElement>(selector: string) =>
  document.querySelector<T>(selector)

enableAutoUnmount(afterEach)

describe('Clientes (ADM-036)', () => {
  beforeEach(() => {
    document.body.innerHTML = ''
    apiMock.mockReset()
    responderCon()
  })

  it('la lista marca "Por revisar" y "Genérico"', async () => {
    const wrapper = await montar()
    const tabla = wrapper.get('[data-testid="tabla-clientes"]')

    expect(tabla.findAll('[data-testid="por-revisar"]')).toHaveLength(1)
    expect(tabla.text()).toContain('Genérico')
    expect(tabla.text()).toContain('477 123 4567')
  })

  it('al editar pide el detalle y muestra el aviso de datos por revisar', async () => {
    const wrapper = await montar()
    await wrapper.get('[data-testid="editar-c1"]').trigger('click')
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/customers/c1', undefined)
    expect(en('[data-testid="aviso-por-revisar"]')).not.toBeNull()
    expect(en('[data-testid="confirmar-fiscales"]')).not.toBeNull()
  })

  it('marcar "Cliente genérico" deshabilita las pestañas fiscal y de domicilio', async () => {
    const wrapper = await montar()
    await wrapper.get('[data-testid="nuevo-cliente"]').trigger('click')
    await flushPromises()

    const fiscales = () => en('[data-testid="pestana-fiscales"]')!
    expect(
      fiscales().hasAttribute('disabled') || fiscales().getAttribute('data-p-disabled') === 'true',
    ).toBe(false)

    en<HTMLInputElement>('[data-testid="generico"] input')!.click()
    await flushPromises()

    expect(fiscales().getAttribute('data-p-disabled')).toBe('true')
    expect(en('[data-testid="pestana-domicilio"]')!.getAttribute('data-p-disabled')).toBe('true')
  })

  it('un 409 rfc_duplicado aparece junto al campo RFC', async () => {
    responderCon((ruta, opciones) =>
      ruta === '/customers/c1' && opciones?.method === 'PUT'
        ? new ApiError({
            tipo: 'conflicto',
            status: 409,
            mensaje: 'Ya existe un cliente con ese RFC.',
            code: 'rfc_duplicado',
          })
        : undefined,
    )
    const wrapper = await montar()
    await wrapper.get('[data-testid="editar-c1"]').trigger('click')
    await flushPromises()

    en<HTMLButtonElement>('[data-testid="guardar-cliente"]')!.click()
    await flushPromises()

    expect(en('[data-testid="error-rfc"]')?.textContent).toContain(
      'Ya existe un cliente con ese RFC.',
    )
  })

  it('el genérico no manda datos fiscales', async () => {
    const wrapper = await montar()
    await wrapper.get('[data-testid="nuevo-cliente"]').trigger('click')
    await flushPromises()
    const escribir = (id: string, valor: string) => {
      const input = en<HTMLInputElement>(`[data-testid="${id}"]`)!
      input.value = valor
      input.dispatchEvent(new Event('input'))
    }
    escribir('telefono', '+52 477 555-1234')
    escribir('nombre', 'Mostrador')
    en<HTMLInputElement>('[data-testid="generico"] input')!.click()
    await flushPromises()

    en<HTMLButtonElement>('[data-testid="guardar-cliente"]')!.click()
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith(
      '/customers',
      expect.objectContaining({
        method: 'POST',
        body: expect.objectContaining({
          telefono: '4775551234',
          esGenerico: true,
          tipoVentaId: 'tv1',
          rfc: null,
          regimenFiscal: null,
        }),
      }),
    )
  })
})
