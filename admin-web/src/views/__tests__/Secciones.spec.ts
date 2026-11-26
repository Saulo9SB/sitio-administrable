import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import type { Seccion, SeccionResumen } from '@/components/secciones/tipos'
import SeccionesView from '../SeccionesView.vue'

type Opciones = { method?: string; body?: unknown }
const apiMock = vi.fn<(ruta: string, opciones?: Opciones) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (ruta: string, opciones?: Opciones) => apiMock(ruta, opciones),
}))

// jsdom no trae matchMedia ni ResizeObserver (los usan el Dialog y el Textarea de PrimeVue).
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
globalThis.ResizeObserver ??= class {
  observe() {}
  unobserve() {}
  disconnect() {}
} as unknown as typeof ResizeObserver

const modificado = { updatedAt: '2026-11-25T00:00:00Z', updatedBy: 'admin' }
const resumen = (
  id: string,
  sortOrder: number,
  title: string | null,
  imageCount: number,
  isVisible: boolean,
): SeccionResumen => ({
  id,
  sortOrder,
  title,
  layout: 'grid',
  isVisible,
  imageCount,
  thumbnailKey: imageCount > 0 ? `secciones/${id}` : null,
  modificado,
})
const SECCIONES = [
  resumen('s1', 1, 'Galería', 3, true),
  resumen('s2', 2, 'Nosotros', 1, true),
  resumen('s3', 3, null, 0, false),
]

const imagen = (id: string, sortOrder: number) => ({
  id,
  imageKey: `secciones/${id}`,
  altText: `Foto número ${sortOrder}`,
  caption: null,
  sortOrder,
  width: 1200,
  height: 800,
})
const seccion = (parcial: Partial<Seccion> = {}): Seccion => ({
  id: 's1',
  sortOrder: 1,
  title: 'Galería',
  description: 'Nuestros trabajos',
  layout: 'grid',
  isVisible: true,
  images: [imagen('i1', 1)],
  modificado,
  avisos: [],
  ...parcial,
})

const conflicto = (mensaje: string, code: string) =>
  new ApiError({ tipo: 'conflicto', status: 409, mensaje, code })

const montados: { unmount: () => void }[] = []

async function montar() {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/', component: SeccionesView }],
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

type Montado = Awaited<ReturnType<typeof montar>>
const titulos = (w: Montado) => w.findAll('[data-testid="titulo"]').map((t) => t.text())
const boton = (etiqueta: string) =>
  document.querySelector<HTMLButtonElement>(`[aria-label="${etiqueta}"]`)!

async function abrirEditor(w: Montado, etiqueta: string) {
  boton(etiqueta).click()
  await flushPromises()
  return w
}

describe('Secciones: lista y orden (ADM-015)', () => {
  beforeEach(() => {
    apiMock.mockReset()
    apiMock.mockImplementation((ruta) =>
      Promise.resolve(ruta === '/sections' ? SECCIONES : undefined),
    )
  })
  afterEach(() => {
    montados.splice(0).forEach((w) => w.unmount())
    document.body.innerHTML = ''
  })

  it('muestra miniatura, título, número de imágenes y estado de cada sección', async () => {
    const w = await montar()

    expect(titulos(w)).toEqual(['Galería', 'Nosotros', 'Sección 3'])
    const galeria = w.get('[data-testid="seccion-s1"]')
    expect(galeria.get('[data-testid="miniatura"]').attributes('src')).toContain(
      'secciones/s1/400.webp',
    )
    expect(galeria.get('[data-testid="conteo"]').text()).toBe('3 imágenes')
    expect(galeria.get('[data-testid="estado"]').text()).toBe('Visible')
    expect(w.get('[data-testid="seccion-s2"] [data-testid="conteo"]').text()).toBe('1 imagen')
    const sinTitulo = w.get('[data-testid="seccion-s3"]')
    expect(sinTitulo.find('[data-testid="miniatura"]').exists()).toBe(false)
    expect(sinTitulo.get('[data-testid="estado"]').text()).toBe('Oculta')
  })

  it('bajar con el botón guarda la lista completa y el foco sigue a la sección movida', async () => {
    const w = await montar()
    const nuevo = [SECCIONES[1]!, SECCIONES[0]!, SECCIONES[2]!]
    apiMock.mockResolvedValueOnce(nuevo)

    expect(boton('Subir Galería').disabled).toBe(true)
    boton('Bajar Galería').focus()
    boton('Bajar Galería').click()
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/sections/order', {
      method: 'PUT',
      body: { ids: ['s2', 's1', 's3'] },
    })
    expect(titulos(w)).toEqual(['Nosotros', 'Galería', 'Sección 3'])
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Bajar Galería')
    expect(w.get('[data-testid="anuncio-orden"]').text()).toBe(
      'Galería quedó en la posición 2 de 3.',
    )
  })

  it('al llegar arriba, el foco pasa al botón que sigue habilitado', async () => {
    await montar()
    apiMock.mockResolvedValueOnce([SECCIONES[1]!, SECCIONES[0]!, SECCIONES[2]!])

    boton('Subir Nosotros').click()
    await flushPromises()

    expect(boton('Subir Nosotros').disabled).toBe(true)
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Bajar Nosotros')
  })

  it('reordena arrastrando una sección sobre otra', async () => {
    const w = await montar()
    apiMock.mockResolvedValueOnce([SECCIONES[1]!, SECCIONES[2]!, SECCIONES[0]!])

    await w.get('[data-testid="seccion-s1"]').trigger('dragstart')
    await w.get('[data-testid="seccion-s3"]').trigger('dragover')
    await w.get('[data-testid="seccion-s3"]').trigger('drop')
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/sections/order', {
      method: 'PUT',
      body: { ids: ['s2', 's3', 's1'] },
    })
    expect(titulos(w)).toEqual(['Nosotros', 'Sección 3', 'Galería'])
  })

  it('si la API rechaza el orden, la lista vuelve al orden anterior y se ve el error', async () => {
    const w = await montar()
    apiMock.mockRejectedValueOnce(
      new ApiError({
        tipo: 'validacion',
        status: 400,
        mensaje: 'Hay datos por corregir.',
        campos: { ids: ['Envía todas las secciones, cada una una vez.'] },
      }),
    )

    boton('Bajar Galería').click()
    await flushPromises()

    expect(titulos(w)).toEqual(['Galería', 'Nosotros', 'Sección 3'])
    expect(w.get('[data-testid="resumen-errores"]').text()).toContain(
      'Envía todas las secciones, cada una una vez.',
    )
  })

  it('si falla el arrastre por un 409, también se revierte con el mensaje de la API', async () => {
    const w = await montar()
    apiMock.mockRejectedValueOnce(conflicto('Otra persona cambió el orden.', 'orden_cambiado'))

    await w.get('[data-testid="seccion-s3"]').trigger('dragstart')
    await w.get('[data-testid="seccion-s1"]').trigger('dragover')
    await w.get('[data-testid="seccion-s1"]').trigger('drop')
    await flushPromises()

    expect(titulos(w)).toEqual(['Galería', 'Nosotros', 'Sección 3'])
    expect(w.get('[data-testid="resumen-errores"]').text()).toContain(
      'Otra persona cambió el orden.',
    )
  })

  it('eliminar pide confirmación con el nombre y el número de imágenes', async () => {
    const w = await montar()

    boton('Eliminar Galería').click()
    await flushPromises()

    expect(document.querySelector('[data-testid="confirmar-accion"]')!.textContent).toContain(
      '¿Eliminar la sección Galería y sus 3 imágenes?',
    )
    expect(apiMock).not.toHaveBeenCalledWith('/sections/s1', expect.anything())

    apiMock.mockImplementation((ruta) =>
      Promise.resolve(ruta === '/sections' ? SECCIONES.slice(1) : undefined),
    )
    document.querySelector<HTMLButtonElement>('[data-testid="confirmar-accion-boton"]')!.click()
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/sections/s1', { method: 'DELETE' })
    expect(titulos(w)).toEqual(['Nosotros', 'Sección 3'])
  })
})

describe('Sección: editor (ADM-016)', () => {
  afterEach(() => {
    montados.splice(0).forEach((w) => w.unmount())
    document.body.innerHTML = ''
  })

  function responder(detalle: Seccion) {
    apiMock.mockReset()
    apiMock.mockImplementation((ruta, opciones) => {
      if (ruta === '/sections' && !opciones?.method) return Promise.resolve(SECCIONES)
      if (ruta === `/sections/${detalle.id}` && !opciones?.method) return Promise.resolve(detalle)
      return Promise.resolve(undefined)
    })
  }

  const interruptor = () =>
    document.querySelector<HTMLInputElement>('[data-testid="mostrar"] input')!

  it('el selector visual ofrece cada diseño y guardar muestra la confirmación', async () => {
    responder(seccion())
    const w = await abrirEditor(await montar(), 'Editar Galería')

    const disenos = w.findAll('[data-testid="disenos"] label')
    expect(disenos.map((d) => d.find('.diseno__nombre').text())).toEqual([
      'Cuadrícula',
      'Carrusel',
      'Alternado',
    ])
    expect(w.findAll('.diseno__miniatura')).toHaveLength(3)
    expect(w.get('[data-testid="diseno-grid"]').classes()).toContain('diseno--elegido')

    await w.get('[data-testid="diseno-carousel"] input').setValue(true)
    await w.get('[data-testid="titulo"]').setValue('  Trabajos recientes ')
    expect(w.get('[data-testid="diseno-carousel"]').classes()).toContain('diseno--elegido')

    apiMock.mockResolvedValueOnce(seccion({ title: 'Trabajos recientes', layout: 'carousel' }))
    await w.get('form').trigger('submit')
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/sections/s1', {
      method: 'PUT',
      body: {
        title: 'Trabajos recientes',
        description: 'Nuestros trabajos',
        layout: 'carousel',
        isVisible: true,
      },
    })
    expect(w.get('[data-testid="exito"]').text()).toContain('Guardamos la sección')
  })

  it('sin imágenes, "Mostrar en el sitio" está deshabilitado y se explica por qué', async () => {
    responder(seccion({ id: 's3', title: null, sortOrder: 3, isVisible: false, images: [] }))
    const w = await abrirEditor(await montar(), 'Editar Sección 3')

    expect(interruptor().disabled).toBe(true)
    const explicacion = w.get('[data-testid="explicacion-mostrar"]')
    expect(explicacion.text()).toContain('Agrega al menos una imagen')
    expect(interruptor().getAttribute('aria-describedby')).toBe(explicacion.attributes('id'))
  })

  it('con imágenes, el interruptor se puede usar', async () => {
    responder(seccion())
    const w = await abrirEditor(await montar(), 'Editar Galería')

    expect(interruptor().disabled).toBe(false)
    expect(w.find('[data-testid="explicacion-mostrar"]').exists()).toBe(false)
  })

  it('un 409 al crear se explica con el mensaje de la API', async () => {
    responder(seccion())
    const w = await montar()
    await w.get('[data-testid="nueva-seccion"]').trigger('click')
    await flushPromises()
    expect(interruptor().disabled).toBe(true)

    apiMock.mockRejectedValueOnce(
      conflicto('El sitio admite como máximo 50 secciones.', 'limite_secciones'),
    )
    await w.get('form').trigger('submit')
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/sections', {
      method: 'POST',
      body: { title: null, description: null, layout: 'grid', isVisible: false },
    })
    expect(w.get('[data-testid="resumen-errores"]').text()).toContain(
      'El sitio admite como máximo 50 secciones.',
    )
  })

  it('al crear la sección, el editor sigue abierto para agregarle imágenes', async () => {
    responder(seccion())
    const w = await montar()
    await w.get('[data-testid="nueva-seccion"]').trigger('click')
    await flushPromises()
    expect(w.find('[data-testid="imagenes-despues"]').exists()).toBe(true)

    apiMock.mockResolvedValueOnce(
      seccion({ id: 's9', title: 'Eventos', isVisible: false, images: [] }),
    )
    await w.get('[data-testid="titulo"]').setValue('Eventos')
    await w.get('form').trigger('submit')
    await flushPromises()

    expect(w.get('h1').text()).toBe('Editar Eventos')
    expect(w.get('[data-testid="exito"]').text()).toContain('Creamos la sección')
    expect(w.find('[data-testid="zona-subida-multiple"]').exists()).toBe(true)
    // No se vuelve a pedir la sección recién creada.
    expect(apiMock).not.toHaveBeenCalledWith('/sections/s9', undefined)
  })

  it('al borrar la última imagen se muestra el aviso de la API y "mostrar" queda apagado', async () => {
    responder(seccion())
    const w = await abrirEditor(await montar(), 'Editar Galería')
    expect(interruptor().checked).toBe(true)

    const mensaje =
      'Era la última imagen de la sección: la sección se ocultó porque una sección visible necesita al menos una imagen.'
    apiMock.mockResolvedValueOnce({
      seccionOculta: true,
      mensaje,
      seccion: seccion({ isVisible: false, images: [], avisos: ['seccion_oculta_sin_imagenes'] }),
    })
    await w.get('[data-testid="eliminar-imagen"]').trigger('click')
    await flushPromises()
    document.querySelector<HTMLButtonElement>('[data-testid="confirmar-accion-boton"]')!.click()
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/section-images/i1', { method: 'DELETE' })
    expect(w.get('[data-testid="aviso-oculta"]').text()).toBe(mensaje)
    expect(interruptor().checked).toBe(false)
    expect(interruptor().disabled).toBe(true)
  })
})
