import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'

import { primeVueOptions } from '@/plugins/primevue'
import { useIdentidadStore } from '@/stores/identidad'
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
    setActivePinia(createPinia())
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

describe('Logo del negocio (ADM-041)', () => {
  const svg = () =>
    new File(['<svg xmlns="http://www.w3.org/2000/svg"></svg>'], 'logo.svg', {
      type: 'image/svg+xml',
    })

  /** XMLHttpRequest falso: responde `status` y `cuerpo` y guarda lo enviado. */
  function xhrFalso(status: number, cuerpo: unknown) {
    const enviados: { metodo: string; ruta: string; datos: FormData }[] = []
    class Xhr {
      upload: {
        onprogress?: (e: { lengthComputable: boolean; loaded: number; total: number }) => void
      } = {}
      status = status
      responseText = JSON.stringify(cuerpo)
      withCredentials = false
      onload?: () => void
      private metodo = ''
      private ruta = ''
      open(metodo: string, ruta: string) {
        this.metodo = metodo
        this.ruta = ruta
      }
      setRequestHeader() {}
      send(datos: FormData) {
        enviados.push({ metodo: this.metodo, ruta: this.ruta, datos })
        this.upload.onprogress?.({ lengthComputable: true, loaded: 1, total: 2 })
        this.onload?.()
      }
    }
    vi.stubGlobal('XMLHttpRequest', Xhr)
    return enviados
  }

  async function elegirLogo(wrapper: Awaited<ReturnType<typeof montar>>['wrapper']) {
    const input = wrapper.get('[data-testid="archivo"]')
    Object.defineProperty(input.element, 'files', { value: [svg()], configurable: true })
    await input.trigger('change')
    await flushPromises()
  }

  beforeEach(() => {
    setActivePinia(createPinia())
    apiMock.mockReset()
    apiMock.mockImplementation((ruta) => Promise.resolve(ruta === '/tema/paletas' ? PALETAS : TEMA))
  })
  afterEach(() => vi.unstubAllGlobals())

  it('sin logo, la vista previa muestra el nombre comercial en texto', async () => {
    const { wrapper } = await montar(IdentidadView)
    expect(wrapper.find('[data-testid="previa-logo"]').exists()).toBe(false)
    expect(wrapper.get('[data-testid="previa-nombre"]').text()).toBe(useIdentidadStore().nombre)
  })

  it('sube el logo con PUT /tema/logo y lo muestra en la vista previa y en el encabezado', async () => {
    const enviados = xhrFalso(200, {
      clave: 'tema/logo/0193.svg',
      alt: 'Logo de Florería Rosa',
      formato: 'svg',
    })
    const { wrapper } = await montar(IdentidadView)
    await wrapper.get('[data-testid="alt-logo"]').setValue('Logo de Florería Rosa')
    expect(wrapper.get('[data-testid="contador-alt-logo"]').text()).toBe('21/150')

    await elegirLogo(wrapper)

    expect(enviados).toHaveLength(1)
    expect(enviados[0]!.metodo).toBe('PUT')
    expect(enviados[0]!.ruta).toBe('/api/admin/tema/logo')
    expect(enviados[0]!.datos.get('alt')).toBe('Logo de Florería Rosa')
    expect(enviados[0]!.datos.get('archivo')).toBeInstanceOf(File)
    const previas = wrapper.findAll('[data-testid="previa-logo"]')
    expect(previas).toHaveLength(2)
    expect(previas[0]!.attributes('src')).toContain('tema/logo/0193.svg')
    expect(useIdentidadStore().logo).toEqual({
      clave: 'tema/logo/0193.svg',
      alt: 'Logo de Florería Rosa',
    })
    expect(wrapper.find('[data-testid="exito-logo"]').exists()).toBe(true)
  })

  it('sin texto alternativo no sube el archivo y marca el campo', async () => {
    const enviados = xhrFalso(200, {})
    const { wrapper } = await montar(IdentidadView)

    await elegirLogo(wrapper)

    expect(enviados).toHaveLength(0)
    expect(wrapper.get('[data-testid="error-alt-logo"]').text()).toBe(
      'El texto alternativo es obligatorio.',
    )
  })

  it('archivo rechazado por la API: mensaje junto al logo y no se pierden los colores sin guardar', async () => {
    xhrFalso(400, {
      title: 'El logo no es válido.',
      code: 'svg_inseguro',
      errors: { archivo: ['El SVG trae scripts o enlaces externos.'] },
    })
    const { wrapper } = await montar(IdentidadView)
    await wrapper.get('[data-testid="paleta-personalizada"] input').setValue(true)
    await wrapper.get('[data-testid="hex-marca"]').setValue('#123456')
    await wrapper.get('[data-testid="hex-acento"]').setValue('#abcdef')
    await wrapper.get('[data-testid="alt-logo"]').setValue('Logo de la tienda')

    await elegirLogo(wrapper)

    expect(wrapper.get('[data-testid="error-imagen"]').text()).toBe(
      'El SVG trae scripts o enlaces externos.',
    )
    expect((wrapper.get('[data-testid="hex-marca"]').element as HTMLInputElement).value).toBe(
      '#123456',
    )
    expect((wrapper.get('[data-testid="hex-acento"]').element as HTMLInputElement).value).toBe(
      '#abcdef',
    )
    expect(wrapper.get('[data-testid="guardar"]').attributes('disabled')).toBeUndefined()
    expect(useIdentidadStore().logo).toBeNull()
  })

  it('un alt rechazado por la API se muestra junto al campo del alt', async () => {
    xhrFalso(400, {
      title: 'El logo no es válido.',
      errors: { alt: ['El texto alternativo debe tener de 3 a 150 caracteres.'] },
    })
    const { wrapper } = await montar(IdentidadView)
    await wrapper.get('[data-testid="alt-logo"]').setValue('Logo')

    await elegirLogo(wrapper)

    expect(wrapper.get('[data-testid="error-alt-logo"]').text()).toContain('de 3 a 150')
    expect(wrapper.find('[data-testid="error-imagen"]').exists()).toBe(false)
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
