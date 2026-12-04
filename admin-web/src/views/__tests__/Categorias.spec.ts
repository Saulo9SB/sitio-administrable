import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import {
  camposSatCambiados,
  resumenAplicarSat,
  type Categoria,
} from '@/components/catalogos/categorias'
import CategoriasView from '../CategoriasView.vue'

const apiMock = vi.fn<(...args: unknown[]) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (...args: unknown[]) => apiMock(...args),
}))

// jsdom no trae matchMedia (lo usa el Dialog de PrimeVue).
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

const MOD = { updatedAt: '2026-12-04T00:00:00Z', updatedBy: 'admin' }
const HERRAMIENTA: Categoria = {
  id: 'c1',
  nombre: 'Herramienta manual',
  slug: 'herramienta-manual',
  orden: 1,
  activa: true,
  mostrarEnMenu: true,
  claveProdServSugerida: '27111600',
  unidadMedidaSugeridaId: null,
  objetoImpuestoSugerido: '02',
  tasaIvaSugerida: 0.16,
  modificado: MOD,
}
const REGALOS: Categoria = {
  ...HERRAMIENTA,
  id: 'c2',
  nombre: 'Regalos',
  slug: 'regalos',
  orden: 2,
  mostrarEnMenu: false,
  claveProdServSugerida: null,
  objetoImpuestoSugerido: null,
  tasaIvaSugerida: null,
}

async function montar() {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/', component: CategoriasView }],
  })
  await router.push('/')
  const wrapper = mount(RouterView, {
    global: { plugins: [[PrimeVue, primeVueOptions], router] },
    attachTo: document.body,
  })
  await flushPromises()
  return wrapper
}

/** Responde la lista y deja que cada prueba agregue sus rutas. */
function apiCon(extra: (ruta: string, opciones?: { method?: string; body?: unknown }) => unknown) {
  apiMock.mockImplementation((ruta, opciones) => {
    const r = extra(ruta as string, opciones as { method?: string; body?: unknown })
    if (r !== undefined) return r instanceof Promise ? r : Promise.resolve(r)
    if (ruta === '/categories') return Promise.resolve([HERRAMIENTA, REGALOS])
    if (ruta === '/unidades-medida') return Promise.resolve([])
    if ((ruta as string).startsWith('/catalogos/sat/')) return Promise.resolve([])
    return Promise.resolve(undefined)
  })
}

describe('Categorías (ADM-020)', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    apiMock.mockReset()
    document.body.innerHTML = ''
  })

  it('lista las categorías con su SAT sugerido y filtra con la búsqueda', async () => {
    apiCon(() => undefined)
    const wrapper = await montar()
    const tabla = wrapper.get('[data-testid="tabla-categorias"]')
    expect(tabla.text()).toContain('Herramienta manual')
    expect(tabla.text()).toContain('27111600 · obj. 02 · 16 %')
    expect(tabla.text()).toContain('En el menú')

    await wrapper.get('[data-testid="buscar"]').setValue('rega')
    expect(wrapper.get('[data-testid="tabla-categorias"]').text()).not.toContain('Herramienta')
    wrapper.unmount()
  })

  it('desactivar una categoría con productos publicados muestra el motivo de la API', async () => {
    apiCon((ruta, op) =>
      ruta === '/categories/c1/estado' && op?.method === 'PATCH'
        ? Promise.reject(
            new ApiError({
              tipo: 'conflicto',
              status: 409,
              code: 'categoria_con_productos',
              mensaje: 'La categoría tiene productos publicados; muévelos o desactívalos primero.',
            }),
          )
        : undefined,
    )
    const wrapper = await montar()
    await wrapper.get('[data-testid="estado-herramienta-manual"]').trigger('click')
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/categories/c1/estado', {
      method: 'PATCH',
      body: { activo: false },
    })
    expect(wrapper.text()).toContain('La categoría tiene productos publicados')
    wrapper.unmount()
  })

  it('al cambiar el SAT ofrece aplicarlo diciendo cuántos productos cambian, y aplica al confirmar', async () => {
    const editada = { ...HERRAMIENTA, objetoImpuestoSugerido: '03' }
    apiCon((ruta, op) => {
      if (ruta === '/categories/c1' && op?.method === 'PUT') return editada
      if (ruta === '/categories/c1/apply-sat') {
        const confirmar = (op!.body as { confirmar: boolean }).confirmar
        return { aplicado: confirmar, productos: { objetoImpuesto: 3 }, total: 3 }
      }
      return undefined
    })
    const wrapper = await montar()
    await wrapper.get('[data-testid="editar-herramienta-manual"]').trigger('click')
    await flushPromises()
    document.querySelector<HTMLButtonElement>('[data-testid="guardar-categoria"]')!.click()
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/categories/c1/apply-sat', {
      method: 'POST',
      body: {
        campos: ['objetoImpuesto'],
        anterior: { claveProdServ: '27111600', objetoImpuesto: '02', tasaIva: 0.16 },
        confirmar: false,
      },
    })
    expect(document.querySelector('[data-testid="previa-aplicar"]')?.textContent).toContain(
      'objeto de impuesto: 3 productos',
    )

    document.querySelector<HTMLButtonElement>('[data-testid="confirmar-aplicar"]')!.click()
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith(
      '/categories/c1/apply-sat',
      expect.objectContaining({ body: expect.objectContaining({ confirmar: true }) }),
    )
    expect(wrapper.get('[data-testid="aviso-aplicado"]').text()).toContain(
      'Se actualizaron 3 productos',
    )
    wrapper.unmount()
  })

  it('guardar sin cambiar el SAT no consulta la vista previa', async () => {
    apiCon((ruta, op) =>
      ruta === '/categories/c1' && op?.method === 'PUT'
        ? { ...HERRAMIENTA, nombre: 'Herramientas' }
        : undefined,
    )
    const wrapper = await montar()
    await wrapper.get('[data-testid="editar-herramienta-manual"]').trigger('click')
    await flushPromises()
    document.querySelector<HTMLButtonElement>('[data-testid="guardar-categoria"]')!.click()
    await flushPromises()

    expect(apiMock).not.toHaveBeenCalledWith('/categories/c1/apply-sat', expect.anything())
    wrapper.unmount()
  })

  it('una vista previa sin productos por cambiar no abre la confirmación', async () => {
    apiCon((ruta, op) => {
      if (ruta === '/categories/c1' && op?.method === 'PUT')
        return { ...HERRAMIENTA, tasaIvaSugerida: 0.08 }
      if (ruta === '/categories/c1/apply-sat') return { aplicado: false, productos: {}, total: 0 }
      return undefined
    })
    const wrapper = await montar()
    await wrapper.get('[data-testid="editar-herramienta-manual"]').trigger('click')
    await flushPromises()
    document.querySelector<HTMLButtonElement>('[data-testid="guardar-categoria"]')!.click()
    await flushPromises()

    expect(document.querySelector('[data-testid="previa-aplicar"]')).toBeNull()
    wrapper.unmount()
  })
})

describe('categorías: lógica de "aplicar SAT"', () => {
  it('solo cuenta como cambiados los campos con otro valor (exento = null)', () => {
    const antes = { claveProdServ: '27111600', objetoImpuesto: '02', tasaIva: 0.16 }
    expect(camposSatCambiados(antes, { ...antes })).toEqual([])
    expect(camposSatCambiados(antes, { ...antes, tasaIva: null, claveProdServ: null })).toEqual([
      'claveProdServ',
      'tasaIva',
    ])
  })

  it('resume solo los campos con productos por cambiar', () => {
    expect(
      resumenAplicarSat({
        aplicado: false,
        productos: { claveProdServ: 1, objetoImpuesto: 0, tasaIva: 4 },
        total: 4,
      }),
    ).toEqual(['clave de producto o servicio: 1 producto', 'tasa de IVA: 4 productos'])
  })
})
