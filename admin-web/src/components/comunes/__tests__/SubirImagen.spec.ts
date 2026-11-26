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
})
