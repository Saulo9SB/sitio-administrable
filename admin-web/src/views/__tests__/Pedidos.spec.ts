import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter, RouterView, type Router } from 'vue-router'

import { primeVueOptions } from '@/plugins/primevue'
import PedidosView from '../PedidosView.vue'

const apiMock = vi.fn<(ruta: string) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (ruta: string) => apiMock(ruta),
}))
vi.mock('@primeuix/themes', async (original) => ({
  ...(await original<typeof import('@primeuix/themes')>()),
  updatePreset: vi.fn<() => void>(),
}))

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

const PEDIDOS = [
  {
    id: 'p1',
    folio: 'F-000123',
    sucursalId: 's1',
    clienteNombre: 'Ana López',
    clienteTelefono: '4771234567',
    tipoEntrega: 'domicilio',
    metodoPago: 'spei',
    estadoPago: 'pendiente',
    estadoEntrega: 'nuevo',
    requiereFactura: true,
    total: 285,
    createdAt: '2026-11-27T16:00:00Z',
    expiresAt: null,
    paidAt: null,
  },
  {
    id: 'p2',
    folio: 'F-000122',
    sucursalId: 's1',
    clienteNombre: 'Luis Ruiz',
    clienteTelefono: '4777654321',
    tipoEntrega: 'recoger',
    metodoPago: 'tarjeta',
    estadoPago: 'pagado',
    estadoEntrega: 'entregado',
    requiereFactura: false,
    total: 120,
    createdAt: '2026-11-27T15:00:00Z',
    expiresAt: null,
    paidAt: '2026-11-27T15:05:00Z',
  },
]

let router: Router
async function montar(ruta = '/pedidos') {
  router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/pedidos', component: PedidosView }],
  })
  await router.push(ruta)
  const wrapper = mount(RouterView, {
    attachTo: document.body,
    global: { plugins: [[PrimeVue, primeVueOptions], router] },
  })
  await flushPromises()
  return wrapper
}

enableAutoUnmount(afterEach)

describe('Pedidos (ADM-030)', () => {
  beforeEach(() => {
    document.body.innerHTML = ''
    apiMock.mockReset()
    apiMock.mockImplementation(async () => ({
      items: PEDIDOS,
      total: 2,
      numeroPagina: 1,
      tamano: 25,
    }))
  })

  it('muestra badges de pago y entrega separados y con texto', async () => {
    const wrapper = await montar()
    const tabla = wrapper.get('[data-testid="tabla-pedidos"]')
    expect(tabla.text()).toContain('F-000123')
    expect(tabla.text()).toContain('477 123 4567')
    expect(tabla.find('[data-estado="pago.pendiente"]').text()).toBe('Pendiente')
    expect(tabla.find('[data-estado="entrega.nuevo"]').text()).toBe('Nuevo')
    expect(tabla.find('[data-estado="pago.pagado"]').text()).toBe('Pagado')
    expect(tabla.find('[data-estado="entrega.entregado"]').text()).toBe('Entregado')
  })

  it('los filtros de la URL llegan a la API', async () => {
    apiMock.mockImplementation(async () => ({
      items: PEDIDOS,
      total: 60,
      numeroPagina: 2,
      tamano: 25,
    }))
    await montar('/pedidos?estadoPago=pagado&tipoEntrega=recoger&pagina=2&estadoEntrega=inventado')
    const listas = apiMock.mock.calls.filter(([r]) => r.startsWith('/orders?'))
    expect(listas).toHaveLength(1)
    expect(listas[0]![0]).toBe('/orders?pagina=2&tamano=25&estadoPago=pagado&tipoEntrega=recoger')
    expect(router.currentRoute.value.query.pagina).toBe('2')
  })

  it('cambiar un filtro lo guarda en la URL y vuelve a la página 1', async () => {
    const wrapper = await montar('/pedidos?pagina=3')
    await wrapper.get('[data-testid="desde"]').setValue('2026-11-01')
    await wrapper.get('[data-testid="desde"]').trigger('change')
    await flushPromises()
    expect(router.currentRoute.value.query).toEqual({ desde: '2026-11-01' })
    expect(apiMock).toHaveBeenLastCalledWith('/orders?pagina=1&tamano=25&desde=2026-11-01')
  })

  it('la búsqueda se guarda en la URL', async () => {
    vi.useFakeTimers()
    const wrapper = await montar()
    await wrapper.get('[data-testid="buscar"]').setValue('F-000123')
    vi.advanceTimersByTime(350)
    vi.useRealTimers()
    await flushPromises()
    expect(router.currentRoute.value.query).toEqual({ q: 'F-000123' })
  })

  it('sin resultados con filtros → estado vacío y botón para limpiar', async () => {
    apiMock.mockImplementation(async () => ({ items: [], total: 0, numeroPagina: 1, tamano: 25 }))
    const wrapper = await montar('/pedidos?metodo=spei')
    expect(wrapper.text()).toContain('No hay pedidos con esos filtros')
    expect(wrapper.find('[data-testid="tabla-pedidos"]').exists()).toBe(false)
    await wrapper.get('[data-testid="limpiar-filtros"]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.query).toEqual({})
  })

  it('sin pedidos y sin filtros → mensaje de bienvenida', async () => {
    apiMock.mockImplementation(async () => ({ items: [], total: 0, numeroPagina: 1, tamano: 25 }))
    const wrapper = await montar()
    expect(wrapper.text()).toContain('Todavía no hay pedidos')
  })

  it('el folio abre el detalle y lo guarda en la URL sin recargar la lista (ADM-032)', async () => {
    const wrapper = await montar('/pedidos?estadoPago=pendiente')
    const listasAntes = apiMock.mock.calls.filter(([r]) => r.startsWith('/orders?')).length
    await wrapper.get('[data-testid="ver-p1"]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.query).toEqual({ estadoPago: 'pendiente', pedido: 'p1' })
    expect(apiMock.mock.calls.filter(([r]) => r.startsWith('/orders?'))).toHaveLength(listasAntes)
  })

  it('un pedido recién pagado se resalta y avisa (ADM-031)', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    apiMock.mockImplementation(async (ruta: string) =>
      ruta.startsWith('/orders/changes')
        ? { items: [{ ...PEDIDOS[0], estadoPago: 'pagado' }], marca: '2026-11-27T17:00:00Z' }
        : { items: PEDIDOS, total: 2, numeroPagina: 1, tamano: 25 },
    )
    const wrapper = await montar()
    await vi.advanceTimersByTimeAsync(30_000)
    await flushPromises()
    vi.useRealTimers()
    expect(apiMock.mock.calls.some(([r]) => r.startsWith('/orders/changes?since='))).toBe(true)
    expect(wrapper.get('[data-testid="aviso-nuevos"]').text()).toContain(
      'Hay 1 pedido nuevo o pagado',
    )
    expect(wrapper.findAll('tr.pedidos__fila--nueva')).toHaveLength(1)
  })
})
