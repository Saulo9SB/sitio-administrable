import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import ImagenesSeccion from '../ImagenesSeccion.vue'
import type { ImagenSeccion, Seccion } from '../tipos'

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
const imagen = (id: string, sortOrder: number, caption: string | null = null): ImagenSeccion => ({
  id,
  imageKey: `secciones/${id}`,
  altText: `Foto número ${sortOrder}`,
  caption,
  sortOrder,
  width: 1200,
  height: 800,
})
const IMAGENES = [imagen('i1', 1, 'Boda en el jardín'), imagen('i2', 2)]
const seccion = (images: ImagenSeccion[]): Seccion => ({
  id: 's1',
  sortOrder: 1,
  title: 'Galería',
  description: null,
  layout: 'grid',
  isVisible: true,
  images,
  modificado,
  avisos: [],
})

const PNG = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0, 0, 0, 13]
const png = (nombre: string) => new File([new Uint8Array(PNG)], nombre, { type: 'image/png' })
let anchoImagen = 1200
const leerDimensiones = () => Promise.resolve({ ancho: anchoImagen, alto: 800 })

const montados: { unmount: () => void }[] = []

function montar(imagenes: ImagenSeccion[] = IMAGENES) {
  const wrapper = mount(ImagenesSeccion, {
    attachTo: document.body,
    props: { seccionId: 's1', imagenes, leerDimensiones },
    global: { plugins: [[PrimeVue, primeVueOptions]] },
  })
  montados.push(wrapper)
  return wrapper
}

type Montado = ReturnType<typeof montar>

async function esperar() {
  for (let i = 0; i < 5; i++) await flushPromises()
}

async function elegir(w: Montado, archivos: File[]) {
  const input = w.get('[data-testid="archivos"]')
  Object.defineProperty(input.element, 'files', { value: archivos, configurable: true })
  await input.trigger('change')
  await esperar()
}

const pendientes = (w: Montado) => w.findAll('[data-testid^="pendiente-"]')
const estados = (w: Montado) =>
  pendientes(w).map((p) => p.get('[data-testid="estado-pendiente"]').text())

/** Llamadas de alta: una por imagen, con su archivo, su alt y su leyenda. */
const altas = () =>
  apiMock.mock.calls
    .filter(([ruta, o]) => ruta === '/sections/s1/images' && o?.method === 'POST')
    .map(([, o]) => o!.body as FormData)

describe('Sección: imágenes (ADM-017)', () => {
  beforeEach(() => {
    apiMock.mockReset()
    anchoImagen = 1200
    // jsdom no genera URLs de vista previa para un File.
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:vista-previa')
    vi.spyOn(URL, 'revokeObjectURL').mockReturnValue(undefined)
  })
  afterEach(() => {
    vi.restoreAllMocks()
    vi.unstubAllGlobals()
    montados.splice(0).forEach((w) => w.unmount())
    document.body.innerHTML = ''
  })

  it('cada imagen exige su texto alternativo antes de subir; sin él no se llama a la API', async () => {
    const w = montar()
    await elegir(w, [png('a.png'), png('b.png')])
    expect(estados(w)).toEqual(['Lista para subir', 'Lista para subir'])

    const alts = w.findAll('[data-testid="alt-pendiente"]')
    await alts[0]!.setValue('Pan')
    await w.get('[data-testid="subir-todas"]').trigger('click')
    await esperar()

    expect(altas()).toHaveLength(0)
    const errores = w.findAll('[data-testid="error-alt-pendiente"]').map((e) => e.text())
    expect(errores).toEqual(['Debe tener entre 5 y 150 caracteres.', 'Es obligatorio.'])
    expect(w.get('[data-testid="resultado-subida"]').text()).toContain('texto alternativo')
    expect(document.activeElement?.getAttribute('data-testid')).toBe('alt-pendiente')
  })

  it('una leyenda de más de 300 caracteres se rechaza junto a esa imagen', async () => {
    const w = montar()
    await elegir(w, [png('a.png')])
    await w.get('[data-testid="alt-pendiente"]').setValue('Pastel de bodas')
    const leyenda = w.get('[data-testid="leyenda-pendiente"]')
    ;(leyenda.element as HTMLInputElement).removeAttribute('maxlength')
    await leyenda.setValue('x'.repeat(301))

    await w.get('[data-testid="subir-todas"]').trigger('click')
    await esperar()

    expect(altas()).toHaveLength(0)
    expect(w.get('[data-testid="error-leyenda-pendiente"]').text()).toBe('Máximo 300 caracteres.')
  })

  it('sube cada imagen en su propia petición y una que falla no impide subir las demás', async () => {
    const w = montar()
    await elegir(w, [png('a.png'), png('b.png'), png('c.png')])
    const alts = w.findAll('[data-testid="alt-pendiente"]')
    await alts[0]!.setValue('Mesa de postres')
    await alts[1]!.setValue('Arreglo de flores')
    await alts[2]!.setValue('Pastel de tres pisos')
    await w.findAll('[data-testid="leyenda-pendiente"]')[2]!.setValue('Boda de Ana y Luis')

    apiMock
      .mockResolvedValueOnce(seccion([...IMAGENES, imagen('i3', 3)]))
      .mockRejectedValueOnce(
        new ApiError({
          tipo: 'validacion',
          status: 400,
          mensaje: 'La imagen debe medir al menos 800 px de ancho.',
          code: 'ancho_insuficiente',
        }),
      )
      .mockResolvedValueOnce(seccion([...IMAGENES, imagen('i3', 3), imagen('i4', 4)]))
    await w.get('[data-testid="subir-todas"]').trigger('click')
    await esperar()

    const enviadas = altas()
    expect(enviadas).toHaveLength(3)
    for (const datos of enviadas) expect(datos.getAll('archivos')).toHaveLength(1)
    expect(enviadas.map((d) => d.get('alt[0]'))).toEqual([
      'Mesa de postres',
      'Arreglo de flores',
      'Pastel de tres pisos',
    ])
    expect(enviadas[0]!.has('leyenda[0]')).toBe(false)
    expect(enviadas[2]!.get('leyenda[0]')).toBe('Boda de Ana y Luis')

    expect(estados(w)).toEqual(['Subida', 'Error', 'Subida'])
    expect(pendientes(w)[1]!.get('[data-testid="error-pendiente"]').text()).toBe(
      'La imagen debe medir al menos 800 px de ancho.',
    )
    expect(w.get('[data-testid="resultado-subida"]').text()).toContain(
      'Se subieron 2 de 3 imágenes',
    )
    // Cada respuesta correcta actualiza la sección en el editor.
    expect(w.emitted('seccion')).toHaveLength(2)

    // Reintentar solo envía la que falló.
    apiMock.mockResolvedValueOnce(seccion([]))
    await w.get('[data-testid="subir-todas"]').trigger('click')
    await esperar()
    expect(altas()).toHaveLength(4)
    expect(altas()[3]!.get('alt[0]')).toBe('Arreglo de flores')
  })

  it('el error de alt de la API (alt[0]) se muestra junto a esa imagen', async () => {
    const w = montar()
    await elegir(w, [png('a.png')])
    await w.get('[data-testid="alt-pendiente"]').setValue('Pastel de bodas')
    apiMock.mockRejectedValueOnce(
      new ApiError({
        tipo: 'validacion',
        status: 400,
        mensaje: 'Hay datos por corregir.',
        campos: { 'alt[0]': ['Debe tener entre 5 y 150 caracteres.'] },
      }),
    )

    await w.get('[data-testid="subir-todas"]').trigger('click')
    await esperar()

    expect(w.get('[data-testid="error-alt-pendiente"]').text()).toBe(
      'Debe tener entre 5 y 150 caracteres.',
    )
  })

  it('un archivo que no es imagen válida se marca y no se sube', async () => {
    anchoImagen = 500
    const w = montar()
    await elegir(w, [png('chica.png')])

    expect(estados(w)).toEqual(['No se puede subir'])
    expect(w.get('[data-testid="error-pendiente"]').text()).toContain('al menos 800 px')
    expect(w.get('[data-testid="subir-todas"]').attributes('disabled')).toBeDefined()
  })

  it('edita el alt y la leyenda de una imagen subida', async () => {
    const w = montar()
    const primera = w.get('[data-testid="imagen-i1"]')
    await primera.get('[data-testid="alt"]').setValue('Jardín de la boda')
    await primera.get('[data-testid="leyenda"]').setValue('')
    apiMock.mockResolvedValueOnce({ ...IMAGENES[0]!, altText: 'Jardín de la boda', caption: null })

    await primera.get('form').trigger('submit')
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/section-images/i1', {
      method: 'PUT',
      body: { alt: 'Jardín de la boda', leyenda: null },
    })
    const emitidos = w.emitted<[ImagenSeccion[]]>('imagenes')!
    const [lista] = emitidos[emitidos.length - 1]!
    expect(lista[0]!.altText).toBe('Jardín de la boda')
  })

  it('un alt demasiado corto no se guarda y el error va junto al campo', async () => {
    const w = montar()
    const primera = w.get('[data-testid="imagen-i1"]')
    await primera.get('[data-testid="alt"]').setValue('Boda')

    await primera.get('form').trigger('submit')
    await flushPromises()

    expect(apiMock).not.toHaveBeenCalled()
    expect(primera.get('[data-testid="error-alt"]').text()).toBe(
      'Debe tener entre 5 y 150 caracteres.',
    )
  })

  it('reemplazar el archivo envía solo el archivo y conserva alt y leyenda', async () => {
    const enviados: { metodo: string; ruta: string; datos: FormData }[] = []
    class Xhr {
      upload = {}
      status = 200
      responseText = JSON.stringify({ ...IMAGENES[0]!, imageKey: 'secciones/nuevo', width: 1600 })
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
        this.onload?.()
      }
    }
    vi.stubGlobal('XMLHttpRequest', Xhr)
    const w = montar()

    await w.get('[data-testid="imagen-i1"] [data-testid="reemplazar"]').trigger('click')
    const input = w.get('[data-testid="imagen-i1"] [data-testid="archivo"]')
    Object.defineProperty(input.element, 'files', { value: [png('nuevo.png')], configurable: true })
    await input.trigger('change')
    await esperar()

    expect(enviados).toHaveLength(1)
    expect(enviados[0]!.metodo).toBe('PUT')
    expect(enviados[0]!.ruta).toBe('/api/admin/section-images/i1/file')
    expect(enviados[0]!.datos.get('archivo')).toBeInstanceOf(File)
    expect(enviados[0]!.datos.has('alt')).toBe(false)
    const emitidos = w.emitted<[ImagenSeccion[]]>('imagenes')!
    const [lista] = emitidos[emitidos.length - 1]!
    expect(lista[0]).toEqual({
      ...IMAGENES[0]!,
      imageKey: 'secciones/nuevo',
      width: 1600,
    })
    expect(lista[0]!.caption).toBe('Boda en el jardín')
  })

  it('eliminar una imagen pide confirmación antes de llamar a la API', async () => {
    const w = montar()
    await w.get('[data-testid="imagen-i2"] [data-testid="eliminar-imagen"]').trigger('click')
    await flushPromises()

    expect(document.querySelector('[data-testid="confirmar-accion"]')!.textContent).toContain(
      '¿Eliminar esta imagen?',
    )
    expect(apiMock).not.toHaveBeenCalled()

    apiMock.mockResolvedValueOnce({
      seccionOculta: false,
      mensaje: null,
      seccion: seccion([IMAGENES[0]!]),
    })
    document.querySelector<HTMLButtonElement>('[data-testid="confirmar-accion-boton"]')!.click()
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/section-images/i2', { method: 'DELETE' })
    expect(w.emitted('seccion')).toHaveLength(1)
    expect(w.find('[data-testid="aviso-oculta"]').exists()).toBe(false)
  })

  it('ordena con botones y arrastre; si la API lo rechaza, vuelve el orden anterior', async () => {
    const w = montar()
    const orden = () =>
      w.findAll('[data-testid^="imagen-i"]').map((i) => i.attributes('data-testid'))

    apiMock.mockResolvedValueOnce(seccion([IMAGENES[1]!, IMAGENES[0]!]))
    ;(document.querySelector('[aria-label="Bajar imagen 1"]') as HTMLButtonElement).click()
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith('/sections/s1/images/order', {
      method: 'PUT',
      body: { ids: ['i2', 'i1'] },
    })
    expect(orden()).toEqual(['imagen-i2', 'imagen-i1'])
    expect(document.activeElement?.getAttribute('data-orden-id')).toBe('i1')

    apiMock.mockRejectedValueOnce(
      new ApiError({
        tipo: 'validacion',
        status: 400,
        mensaje: 'Hay datos por corregir.',
        campos: { ids: ['Envía todas las imágenes de esta sección.'] },
      }),
    )
    await w.get('[data-testid="imagen-i2"]').trigger('dragstart')
    await w.get('[data-testid="imagen-i1"]').trigger('dragover')
    await w.get('[data-testid="imagen-i1"]').trigger('drop')
    await flushPromises()

    expect(apiMock).toHaveBeenLastCalledWith('/sections/s1/images/order', {
      method: 'PUT',
      body: { ids: ['i1', 'i2'] },
    })
    expect(orden()).toEqual(['imagen-i2', 'imagen-i1'])
    expect(w.get('[data-testid="error-imagenes"]').text()).toContain(
      'Envía todas las imágenes de esta sección.',
    )
  })
})
