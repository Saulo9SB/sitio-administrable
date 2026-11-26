import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import HomeContenidoView from '../HomeContenidoView.vue'

const apiMock = vi.fn<(...args: unknown[]) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (...args: unknown[]) => apiMock(...args),
}))

// jsdom no trae ResizeObserver (lo usa el Textarea con auto-resize de PrimeVue).
globalThis.ResizeObserver ??= class {
  observe() {}
  unobserve() {}
  disconnect() {}
} as unknown as typeof ResizeObserver

const modificado = { updatedAt: '2026-11-25T00:00:00Z', updatedBy: 'system' }
const HOME = {
  title: 'Florería Rosa',
  objective: 'Flores frescas para cada ocasión.',
  heroImageKey: null,
  heroImageAlt: null,
  modificado,
}

const PNG = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0, 0, 0, 13]
const png = () => new File([new Uint8Array(PNG)], 'hero.png', { type: 'image/png' })

/** Ancho que "mide" la imagen elegida en cada prueba (jsdom no decodifica imágenes). */
let anchoImagen = 2000
const leerDimensiones = () => Promise.resolve({ ancho: anchoImagen, alto: 900 })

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

const montados: { unmount: () => void }[] = []

async function montar() {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/', component: HomeContenidoView, props: { leerDimensiones } }],
  })
  await router.push('/')
  const wrapper = mount(RouterView, {
    attachTo: document.body,
    global: { plugins: [[PrimeVue, primeVueOptions], router] },
  })
  await flushPromises()
  montados.push(wrapper)
  return wrapper
}

async function elegirImagen(wrapper: Awaited<ReturnType<typeof montar>>) {
  const input = wrapper.get('[data-testid="archivo"]')
  Object.defineProperty(input.element, 'files', { value: [png()], configurable: true })
  await input.trigger('change')
  await flushPromises()
}

describe('Home: editor con vista previa (ADM-014)', () => {
  beforeEach(() => {
    apiMock.mockReset()
    apiMock.mockResolvedValue(HOME)
    anchoImagen = 2000
  })
  afterEach(() => {
    vi.unstubAllGlobals()
    montados.splice(0).forEach((w) => w.unmount())
  })

  it('carga el Home y la vista previa sigue lo que se escribe, con contador por campo', async () => {
    const wrapper = await montar()

    expect(apiMock).toHaveBeenCalledWith('/home')
    expect(wrapper.get('[data-testid="previa-titulo"]').text()).toBe('Florería Rosa')
    expect(wrapper.get('[data-testid="contador-titulo"]').text()).toBe('13/120')
    expect(wrapper.get('[data-testid="contador-objetivo"]').text()).toBe('33/1000')
    expect(wrapper.get('[data-testid="contador-alt-hero"]').text()).toBe('0/150')
    // Sin imagen, la vista previa usa el fondo de marca como el sitio público.
    expect(wrapper.get('[data-testid="previa-hero"]').classes()).toContain(
      'hero-previa--sin-imagen',
    )

    await wrapper.get('[data-testid="titulo"]').setValue('Rosas y más')
    await wrapper.get('[data-testid="objetivo"]').setValue('Arreglos a domicilio.')

    expect(wrapper.get('[data-testid="previa-titulo"]').text()).toBe('Rosas y más')
    expect(wrapper.get('[data-testid="previa-objetivo"]').text()).toBe('Arreglos a domicilio.')
    expect(wrapper.get('[data-testid="contador-titulo"]').text()).toBe('11/120')
    expect(wrapper.get('[data-testid="titulo"]').attributes('maxlength')).toBe('120')
    expect(wrapper.get('[data-testid="objetivo"]').attributes('maxlength')).toBe('1000')
  })

  it('guarda título y objetivo con PUT /home', async () => {
    const wrapper = await montar()
    apiMock.mockResolvedValueOnce({ ...HOME, title: 'Rosas y más' })
    await wrapper.get('[data-testid="titulo"]').setValue('  Rosas y más ')

    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/home', {
      method: 'PUT',
      body: { title: 'Rosas y más', objective: HOME.objective },
    })
    expect(wrapper.find('[data-testid="exito"]').exists()).toBe(true)
  })

  it('valida en el navegador: textos fuera de rango no llegan a la API', async () => {
    const wrapper = await montar()
    await wrapper.get('[data-testid="titulo"]').setValue('ab')
    await wrapper.get('[data-testid="objetivo"]').setValue('   ')

    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(wrapper.get('[data-testid="error-titulo"]').text()).toBe(
      'Debe tener entre 3 y 120 caracteres.',
    )
    expect(wrapper.get('[data-testid="error-objetivo"]').text()).toBe('Es obligatorio.')
    expect(apiMock).not.toHaveBeenCalledWith('/home', expect.objectContaining({ method: 'PUT' }))
  })

  it('un 400 del PUT pone cada error junto a su campo y en el resumen', async () => {
    const wrapper = await montar()
    apiMock.mockRejectedValueOnce(
      new ApiError({
        tipo: 'validacion',
        status: 400,
        mensaje: 'Hay datos por corregir.',
        campos: { objective: ['Debe tener entre 10 y 1000 caracteres.'] },
      }),
    )
    await wrapper.get('[data-testid="objetivo"]').setValue('Flores frescas y bonitas.')

    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(wrapper.get('[data-testid="error-objetivo"]').text()).toBe(
      'Debe tener entre 10 y 1000 caracteres.',
    )
    expect(wrapper.find('[data-testid="error-titulo"]').exists()).toBe(false)
    expect(wrapper.get('[data-testid="resumen-errores"]').text()).toContain('Objetivo')
    // Lo escrito no se pierde.
    expect((wrapper.get('[data-testid="objetivo"]').element as HTMLTextAreaElement).value).toBe(
      'Flores frescas y bonitas.',
    )
  })

  it('sube la imagen principal con PUT /home/hero y la vista previa la usa de fondo', async () => {
    const enviados = xhrFalso(200, {
      ...HOME,
      heroImageKey: 'home/0193abc',
      heroImageAlt: 'Ramo de rosas rojas',
    })
    const wrapper = await montar()
    await wrapper.get('[data-testid="titulo"]').setValue('Título sin guardar')
    await wrapper.get('[data-testid="alt-hero"]').setValue('Ramo de rosas rojas')

    await elegirImagen(wrapper)

    expect(enviados).toHaveLength(1)
    expect(enviados[0]!.metodo).toBe('PUT')
    expect(enviados[0]!.ruta).toBe('/api/admin/home/hero')
    expect(enviados[0]!.datos.get('alt')).toBe('Ramo de rosas rojas')
    expect(enviados[0]!.datos.get('archivo')).toBeInstanceOf(File)
    const imagen = wrapper.get('[data-testid="previa-imagen"]')
    expect(imagen.attributes('src')).toContain('home/0193abc/1600.webp')
    expect(imagen.attributes('alt')).toBe('Ramo de rosas rojas')
    // El título que se estaba editando no se pierde al subir la imagen.
    expect(wrapper.get('[data-testid="previa-titulo"]').text()).toBe('Título sin guardar')
  })

  it('una imagen de menos de 1600 px se rechaza junto al campo sin llamar a la API', async () => {
    const enviados = xhrFalso(200, {})
    anchoImagen = 1200
    const wrapper = await montar()
    await wrapper.get('[data-testid="alt-hero"]').setValue('Ramo de rosas rojas')

    await elegirImagen(wrapper)

    expect(enviados).toHaveLength(0)
    expect(wrapper.get('[data-testid="error-imagen"]').text()).toContain('al menos 1600 px')
  })

  it('sin texto alternativo no se sube la imagen y el error va junto al alt', async () => {
    const enviados = xhrFalso(200, {})
    const wrapper = await montar()

    await elegirImagen(wrapper)

    expect(enviados).toHaveLength(0)
    expect(wrapper.get('[data-testid="error-alt-hero"]').text()).toBe('Es obligatorio.')
  })

  it('errores de la API al subir: el de la imagen junto a la imagen y el del alt junto al alt', async () => {
    xhrFalso(400, {
      title: 'La imagen no es válida.',
      detail: 'La imagen debe medir al menos 1600 px de ancho.',
      code: 'ancho_insuficiente',
    })
    const wrapper = await montar()
    await wrapper.get('[data-testid="alt-hero"]').setValue('Ramo de rosas rojas')
    await elegirImagen(wrapper)
    expect(wrapper.get('[data-testid="error-imagen"]').text()).toBe(
      'La imagen debe medir al menos 1600 px de ancho.',
    )

    xhrFalso(400, {
      title: 'Hay datos por corregir.',
      errors: { alt: ['Debe tener entre 5 y 150 caracteres.'] },
    })
    await elegirImagen(wrapper)
    expect(wrapper.get('[data-testid="error-alt-hero"]').text()).toBe(
      'Debe tener entre 5 y 150 caracteres.',
    )
    expect(wrapper.find('[data-testid="error-imagen"]').exists()).toBe(false)
  })
})
