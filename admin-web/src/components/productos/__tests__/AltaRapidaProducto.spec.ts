import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter } from 'vue-router'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import AltaRapidaProducto from '../AltaRapidaProducto.vue'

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

const PNG = new Uint8Array([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0, 0, 0, 13])
const foto = () => new File([PNG], 'foto.png', { type: 'image/png' })

enableAutoUnmount(afterEach)

async function montar(ancho = 1000) {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/', component: { template: '<p />' } },
      { path: '/productos/:id', name: 'producto', component: { template: '<p />' } },
    ],
  })
  await router.push('/')
  const wrapper = mount(AltaRapidaProducto, {
    attachTo: document.body,
    props: { visible: true, leerDimensiones: async () => ({ ancho, alto: ancho }) },
    global: { plugins: [[PrimeVue, primeVueOptions], router] },
  })
  await flushPromises()
  return { wrapper, router }
}

const en = <T extends Element = HTMLElement>(selector: string) =>
  document.querySelector<T>(selector)

async function llenar(nombre: string) {
  const input = en<HTMLInputElement>('[data-testid="alta-nombre"]')!
  input.value = nombre
  input.dispatchEvent(new Event('input'))
  const archivo = en<HTMLInputElement>('[data-testid="alta-archivo"]')!
  Object.defineProperty(archivo, 'files', { value: [foto()], configurable: true })
  archivo.dispatchEvent(new Event('change'))
  await flushPromises()
}

describe('Alta rápida de producto (ADM-022)', () => {
  beforeEach(() => {
    document.body.innerHTML = ''
    apiMock.mockReset()
    // Vista previa: jsdom no crea URLs de objetos para un File.
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:vista')
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {})
  })

  it('crea el borrador con nombre e imagen y abre su formulario', async () => {
    apiMock.mockResolvedValue({
      id: 'p1',
      sku: 'P-000001',
      nombre: 'Rosa',
      slug: 'rosa',
      estado: 'borrador',
      imagenPrincipal: 'productos/x',
    })
    const { router } = await montar()
    await llenar('  Rosa roja  ')

    en<HTMLButtonElement>('[data-testid="alta-crear"]')!.click()
    await flushPromises()

    const [ruta, opciones] = apiMock.mock.calls[0]!
    expect(ruta).toBe('/products')
    expect(opciones?.method).toBe('POST')
    const body = opciones?.body as FormData
    expect(body.get('nombre')).toBe('Rosa roja')
    expect((body.get('archivo') as File).name).toBe('foto.png')
    expect(router.currentRoute.value.fullPath).toBe('/productos/p1')
  })

  it('el nombre duplicado (409) aparece junto al campo', async () => {
    apiMock.mockRejectedValue(
      new ApiError({
        tipo: 'conflicto',
        status: 409,
        mensaje: 'Ya existe un producto con ese nombre.',
        code: 'nombre_duplicado',
      }),
    )
    const { router } = await montar()
    await llenar('Rosa roja')

    en<HTMLButtonElement>('[data-testid="alta-crear"]')!.click()
    await flushPromises()

    expect(en('[data-testid="error-nombre"]')?.textContent).toContain(
      'Ya existe un producto con ese nombre.',
    )
    expect(router.currentRoute.value.fullPath).toBe('/')
  })

  it('una imagen angosta se rechaza en el navegador y no se sube', async () => {
    await montar(500)
    await llenar('Rosa roja')

    expect(en('[data-testid="error-archivo"]')?.textContent).toContain('al menos 800 px')
    expect(en<HTMLButtonElement>('[data-testid="alta-crear"]')!.disabled).toBe(true)
    expect(apiMock).not.toHaveBeenCalled()
  })
})
