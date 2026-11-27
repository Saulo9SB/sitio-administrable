import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import ZonasEntregaView from '../ZonasEntregaView.vue'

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

const ZONAS = [
  {
    id: 'z1',
    sucursalId: 's1',
    nombre: 'Centro',
    costo: 45,
    minimoCompra: 300,
    activa: true,
    cps: [
      { cp: '37000', colonia: null },
      { cp: '37100', colonia: 'Obregón' },
    ],
  },
]

function responder(extra?: (ruta: string, o?: { method?: string; body?: unknown }) => unknown) {
  apiMock.mockImplementation(async (ruta, o) => {
    const r = extra?.(ruta, o)
    if (r instanceof Error) throw r
    if (r !== undefined) return r
    if (ruta === '/empresas') return [{ id: 'e1' }]
    if (ruta.startsWith('/empresas/e1/sucursales'))
      return [{ id: 's1', nombre: 'Centro', abreviatura: 'CEN' }]
    if (ruta.startsWith('/delivery-zones?')) return ZONAS
    return {}
  })
}

async function montar() {
  const w = mount(ZonasEntregaView, {
    attachTo: document.body,
    global: { plugins: [[PrimeVue, primeVueOptions]] },
  })
  await flushPromises()
  return w
}

enableAutoUnmount(afterEach)

describe('Zonas de entrega (ADM-029)', () => {
  beforeEach(() => {
    document.body.innerHTML = ''
    apiMock.mockReset()
    responder()
  })

  it('lista las zonas de la primera sucursal', async () => {
    const w = await montar()
    expect(apiMock).toHaveBeenCalledWith('/delivery-zones?sucursal=s1', undefined)
    const t = w.get('[data-testid="tabla-zonas"]').text()
    expect(t).toContain('Centro')
    expect(t).toContain('37000, 37100 (Obregón)')
    expect(t).toContain('$45.00')
    expect(t).toContain('$300.00')
  })

  it('un CP inválido se muestra junto al campo y no se envía', async () => {
    const w = await montar()
    await w.get('[data-testid="nueva-zona"]').trigger('click')
    await flushPromises()
    const cps = document.querySelector<HTMLTextAreaElement>('[data-testid="cps-zona"]')!
    cps.value = '3700'
    cps.dispatchEvent(new Event('input'))
    document
      .querySelector<HTMLFormElement>('[data-testid="form-zona"]')!
      .dispatchEvent(new Event('submit'))
    await flushPromises()
    expect(document.querySelector('[data-testid="error-cps"]')!.textContent).toContain(
      '«3700» no es un código postal',
    )
    expect(apiMock.mock.calls.some(([, o]) => o?.method === 'POST')).toBe(false)
  })

  it('crea una zona con los CP leídos', async () => {
    const w = await montar()
    await w.get('[data-testid="nueva-zona"]').trigger('click')
    await flushPromises()
    const nombre = document.querySelector<HTMLInputElement>('[data-testid="nombre-zona"]')!
    nombre.value = 'Norte'
    nombre.dispatchEvent(new Event('input'))
    const cps = document.querySelector<HTMLTextAreaElement>('[data-testid="cps-zona"]')!
    cps.value = '37200\n37210 Jardines'
    cps.dispatchEvent(new Event('input'))
    document
      .querySelector<HTMLFormElement>('[data-testid="form-zona"]')!
      .dispatchEvent(new Event('submit'))
    await flushPromises()
    const post = apiMock.mock.calls.find(([, o]) => o?.method === 'POST')!
    expect(post[0]).toBe('/delivery-zones')
    expect(post[1]!.body).toMatchObject({
      sucursalId: 's1',
      nombre: 'Norte',
      cps: [
        { cp: '37200', colonia: null },
        { cp: '37210', colonia: 'Jardines' },
      ],
    })
  })

  it('un 400 del servidor en cps aparece junto al campo', async () => {
    responder((ruta, o) =>
      ruta === '/delivery-zones' && o?.method === 'POST'
        ? new ApiError({
            tipo: 'validacion',
            status: 400,
            mensaje: 'Revisa los datos.',
            campos: { cps: ['El CP 37999 no existe en el catálogo.'] },
          })
        : undefined,
    )
    const w = await montar()
    await w.get('[data-testid="nueva-zona"]').trigger('click')
    await flushPromises()
    const cps = document.querySelector<HTMLTextAreaElement>('[data-testid="cps-zona"]')!
    cps.value = '37999'
    cps.dispatchEvent(new Event('input'))
    document
      .querySelector<HTMLFormElement>('[data-testid="form-zona"]')!
      .dispatchEvent(new Event('submit'))
    await flushPromises()
    expect(document.querySelector('[data-testid="error-cps"]')!.textContent).toContain(
      '37999 no existe',
    )
  })
})
