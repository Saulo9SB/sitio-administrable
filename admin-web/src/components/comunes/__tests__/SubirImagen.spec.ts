import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'

import SubirImagen from '../SubirImagen.vue'
import { formatoPorFirma, TAMANO_MAXIMO, validarImagen } from '../imagenes'
import { primeVueOptions } from '@/plugins/primevue'

const PNG = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0, 0, 0, 13]
const archivo = (bytes: number[], tamano = bytes.length, nombre = 'foto.png') => {
  const contenido = new Uint8Array(tamano)
  contenido.set(bytes)
  return new File([contenido], nombre, { type: 'image/png' })
}
const dims = (ancho: number) => () => Promise.resolve({ ancho, alto: 600 })
const svg = () =>
  new File(['<?xml version="1.0"?>\n<svg xmlns="http://www.w3.org/2000/svg"></svg>'], 'logo.svg', {
    type: 'image/svg+xml',
  })

describe('validación de imágenes en el navegador (ADM-013)', () => {
  it('reconoce el formato por los bytes, no por la extensión', () => {
    expect(formatoPorFirma(new Uint8Array(PNG))).toBe('png')
    expect(formatoPorFirma(new Uint8Array([0xff, 0xd8, 0xff, 0xe0]))).toBe('jpeg')
    expect(formatoPorFirma(new Uint8Array([0x4d, 0x5a, 0x90, 0]))).toBeUndefined()
  })

  it('un .exe renombrado a .jpg se rechaza', async () => {
    const r = await validarImagen(
      archivo([0x4d, 0x5a, 0x90, 0], 4, 'virus.jpg'),
      'producto',
      dims(1000),
    )
    expect(r).toEqual({ ok: false, error: 'El archivo no es una imagen JPG, PNG o WebP.' })
  })

  it('más de 5 MB se rechaza sin leer dimensiones', async () => {
    const lector = vi.fn<(archivo: Blob) => Promise<{ ancho: number; alto: number }>>(dims(2000))
    const r = await validarImagen(archivo(PNG, TAMANO_MAXIMO + 1), 'hero', lector)
    expect(r.ok).toBe(false)
    expect(lector).not.toHaveBeenCalled()
  })

  it('el ancho mínimo depende del uso', async () => {
    expect((await validarImagen(archivo(PNG), 'hero', dims(1599))).ok).toBe(false)
    expect((await validarImagen(archivo(PNG), 'seccion', dims(800))).ok).toBe(true)
  })

  it('logo (ADM-041): acepta SVG sin leer dimensiones; otros usos no', async () => {
    const lector = vi.fn<(archivo: Blob) => Promise<{ ancho: number; alto: number }>>(dims(10))
    expect(await validarImagen(svg(), 'logo', lector)).toEqual({ ok: true, formato: 'svg' })
    expect(lector).not.toHaveBeenCalled()
    expect(await validarImagen(svg(), 'producto', lector)).toEqual({
      ok: false,
      error: 'El archivo no es una imagen JPG, PNG o WebP.',
    })
  })

  it('logo (ADM-041): máximo 1 MB y sin JPG', async () => {
    const pesado = await validarImagen(archivo(PNG, 1024 * 1024 + 1), 'logo', dims(400))
    expect(pesado).toEqual({
      ok: false,
      error: 'La imagen pesa más de 1 MB. Redúcela antes de subirla.',
    })
    // 1 MB y un byte sigue siendo válido para los demás usos (máximo 5 MB).
    expect((await validarImagen(archivo(PNG, 1024 * 1024 + 1), 'seccion', dims(800))).ok).toBe(true)
    const jpg = await validarImagen(archivo([0xff, 0xd8, 0xff, 0xe0]), 'logo', dims(400))
    expect(jpg).toEqual({ ok: false, error: 'El archivo no es una imagen PNG, WebP o SVG.' })
  })
})

describe('SubirImagen', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('un archivo de más de 5 MB se rechaza en el navegador sin llamar a la API', async () => {
    const xhr = vi.fn<() => void>()
    vi.stubGlobal('XMLHttpRequest', xhr)
    const wrapper = mount(SubirImagen, {
      props: { uso: 'producto', ruta: '/imagenes/validar', leerDimensiones: dims(1000) },
      global: { plugins: [[PrimeVue, primeVueOptions]] },
    })

    const input = wrapper.get('[data-testid="archivo"]')
    Object.defineProperty(input.element, 'files', { value: [archivo(PNG, TAMANO_MAXIMO + 10)] })
    await input.trigger('change')
    await flushPromises()

    expect(wrapper.get('[data-testid="error-imagen"]').text()).toContain('5 MB')
    expect(xhr).not.toHaveBeenCalled()
    expect(wrapper.emitted('error')).toHaveLength(1)
  })

  it('una imagen válida se sube con progreso', async () => {
    const enviados: FormData[] = []
    class XhrFalso {
      upload: {
        onprogress?: (e: { lengthComputable: boolean; loaded: number; total: number }) => void
      } = {}
      status = 200
      responseText = '{"ancho":1000}'
      withCredentials = false
      onload?: () => void
      onerror?: () => void
      open() {}
      setRequestHeader() {}
      send(datos: FormData) {
        enviados.push(datos)
        this.upload.onprogress?.({ lengthComputable: true, loaded: 50, total: 100 })
        this.onload?.()
      }
    }
    vi.stubGlobal('XMLHttpRequest', XhrFalso)
    const wrapper = mount(SubirImagen, {
      props: {
        uso: 'producto',
        ruta: '/imagenes/validar',
        campos: { uso: 'producto' },
        leerDimensiones: dims(1000),
      },
      global: { plugins: [[PrimeVue, primeVueOptions]] },
    })

    const input = wrapper.get('[data-testid="archivo"]')
    Object.defineProperty(input.element, 'files', { value: [archivo(PNG, 100)] })
    await input.trigger('change')
    await flushPromises()

    expect(enviados[0]!.get('uso')).toBe('producto')
    expect(wrapper.emitted('subida')![0]).toEqual([{ ancho: 1000 }])
  })

  it('con metodo PUT usa PUT y muestra el error del archivo de un 400 por campo (API-069)', async () => {
    const metodos: string[] = []
    class XhrRechazo {
      upload = {}
      status = 400
      responseText = JSON.stringify({
        title: 'El logo no es válido.',
        code: 'svg_inseguro',
        errors: { archivo: ['El SVG trae contenido no permitido.'] },
      })
      withCredentials = false
      onload?: () => void
      open(metodo: string) {
        metodos.push(metodo)
      }
      setRequestHeader() {}
      send() {
        this.onload?.()
      }
    }
    vi.stubGlobal('XMLHttpRequest', XhrRechazo)
    const wrapper = mount(SubirImagen, {
      props: { uso: 'logo', ruta: '/tema/logo', metodo: 'PUT', campos: { alt: 'Logo' } },
      global: { plugins: [[PrimeVue, primeVueOptions]] },
    })
    expect(wrapper.get('[data-testid="archivo"]').attributes('accept')).toContain('image/svg+xml')

    const input = wrapper.get('[data-testid="archivo"]')
    Object.defineProperty(input.element, 'files', { value: [svg()] })
    await input.trigger('change')
    await flushPromises()

    expect(metodos).toEqual(['PUT'])
    expect(wrapper.get('[data-testid="error-imagen"]').text()).toBe(
      'El SVG trae contenido no permitido.',
    )
  })

  it('si antesDeSubir dice que no, el archivo válido no se envía', async () => {
    const xhr = vi.fn<() => void>()
    vi.stubGlobal('XMLHttpRequest', xhr)
    const wrapper = mount(SubirImagen, {
      props: { uso: 'logo', ruta: '/tema/logo', antesDeSubir: () => false },
      global: { plugins: [[PrimeVue, primeVueOptions]] },
    })
    const input = wrapper.get('[data-testid="archivo"]')
    Object.defineProperty(input.element, 'files', { value: [svg()] })
    await input.trigger('change')
    await flushPromises()

    expect(xhr).not.toHaveBeenCalled()
    expect(wrapper.find('[data-testid="error-imagen"]').exists()).toBe(false)
  })
})
