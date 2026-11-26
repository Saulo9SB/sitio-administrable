import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'

import { primeVueOptions } from '@/plugins/primevue'
import IdentidadView from '../IdentidadView.vue'
import MarcasView from '../MarcasView.vue'

const apiMock = vi.fn<(...args: unknown[]) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (...args: unknown[]) => apiMock(...args),
}))
vi.mock('@primeuix/themes', async (original) => ({
  ...(await original<typeof import('@primeuix/themes')>()),
  updatePreset: vi.fn<() => void>(),
}))

const PALETAS = [
  {
    id: 'p-base',
    clave: 'base',
    nombre: 'Base',
    colorMarca: '#1d4f80',
    colorAcento: '#dd620b',
    esPredefinida: true,
  },
  {
    id: 'p-flor',
    clave: 'floreria',
    nombre: 'Florería',
    colorMarca: '#2e6a4f',
    colorAcento: '#e2577a',
    esPredefinida: true,
  },
]
const TEMA = {
  paleta: PALETAS[0],
  colorMarca: '#1d4f80',
  colorAcento: '#dd620b',
  personalizado: false,
  logoClave: null,
  logoAlt: null,
  modificado: { updatedAt: '2026-11-25T00:00:00Z', updatedBy: 'system' },
}

async function montar(componente: typeof IdentidadView | typeof MarcasView) {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/', component: componente },
      { path: '/otra', component: { template: '<p />' } },
    ],
  })
  await router.push('/')
  // Dentro de <RouterView>, como en la app: así funcionan los guards de la vista (onBeforeRouteLeave).
  const wrapper = mount(RouterView, { global: { plugins: [[PrimeVue, primeVueOptions], router] } })
  await flushPromises()
  return { wrapper, router }
}

describe('Identidad (ADM-039)', () => {
  beforeEach(() => {
    apiMock.mockReset()
    apiMock.mockImplementation((ruta) => Promise.resolve(ruta === '/tema/paletas' ? PALETAS : TEMA))
  })

  it('muestra la vista previa en claro y oscuro y habilita Guardar al cambiar de paleta', async () => {
    const { wrapper } = await montar(IdentidadView)

    expect(wrapper.findAll('figure.previa')).toHaveLength(2)
    expect(wrapper.get('[data-testid="guardar"]').attributes('disabled')).toBeDefined()

    await wrapper.get('[data-testid="paleta-floreria"] input').setValue(true)
    expect(wrapper.get('[data-testid="guardar"]').attributes('disabled')).toBeUndefined()
  })

  it('un hex inválido marca el campo y el resumen sin llamar a la API', async () => {
    const { wrapper } = await montar(IdentidadView)
    await wrapper.get('[data-testid="paleta-personalizada"] input').setValue(true)
    await wrapper.get('[data-testid="hex-marca"]').setValue('#12')

    await wrapper.get('form').trigger('submit')

    expect(wrapper.get('[data-testid="resumen-errores"]').text()).toContain('Color de marca')
    expect(apiMock).not.toHaveBeenCalledWith('/tema', expect.objectContaining({ method: 'PUT' }))
  })

  it('avisa cuando el generador tuvo que ajustar el color', async () => {
    const { wrapper } = await montar(IdentidadView)
    await wrapper.get('[data-testid="paleta-personalizada"] input').setValue(true)
    await wrapper.get('[data-testid="hex-marca"]').setValue('#ffee00')
    await wrapper.get('[data-testid="hex-acento"]').setValue('#ffff66')

    expect(wrapper.find('[data-testid="aviso-ajuste"]').text()).toContain('Ajustamos tu color')
  })

  it('salir con cambios sin guardar pide confirmación', async () => {
    const { wrapper, router } = await montar(IdentidadView)
    await wrapper.get('[data-testid="paleta-floreria"] input').setValue(true)

    await router.push('/otra')
    await flushPromises()

    expect(router.currentRoute.value.path).toBe('/')
    expect(document.body.textContent).toContain('¿Salir sin guardar?')
  })
})

describe('Marcas (ADM-042)', () => {
  const MARCAS = [
    {
      id: 'm1',
      nombre: 'Truper',
      slug: 'truper',
      activa: true,
      orden: 0,
      productos: 4,
      productosPublicados: 3,
    },
    {
      id: 'm2',
      nombre: 'Pretul',
      slug: 'pretul',
      activa: true,
      orden: 1,
      productos: 0,
      productosPublicados: 0,
    },
  ]

  beforeEach(() => {
    apiMock.mockReset()
    apiMock.mockResolvedValue(MARCAS)
  })

  it('lista las marcas con cuántos productos las usan y filtra con la búsqueda', async () => {
    const { wrapper } = await montar(MarcasView)
    expect(wrapper.get('[data-testid="tabla-marcas"]').text()).toContain('Truper')

    await wrapper.get('[data-testid="buscar"]').setValue('pre')
    expect(wrapper.get('[data-testid="tabla-marcas"]').text()).not.toContain('Truper')
  })

  it('desactivar una marca con productos publicados pide confirmación diciendo cuántos', async () => {
    const { wrapper } = await montar(MarcasView)

    await wrapper.get('[data-testid="estado-truper"]').trigger('click')
    await flushPromises()

    expect(document.body.textContent).toContain('3 productos publicados la tienen')
    expect(apiMock).not.toHaveBeenCalledWith('/marcas/m1/estado', expect.anything())
  })

  it('desactivar una marca sin productos publicados no pide confirmación', async () => {
    const { wrapper } = await montar(MarcasView)
    await wrapper.get('[data-testid="estado-pretul"]').trigger('click')
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith('/marcas/m2/estado', {
      method: 'PATCH',
      body: { activo: false },
    })
  })
})
