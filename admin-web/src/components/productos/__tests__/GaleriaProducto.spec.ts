import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import type { ImagenProducto } from '../tipos'
import GaleriaProducto from '../GaleriaProducto.vue'

type Opciones = { method?: string; body?: unknown }
const apiMock = vi.fn<(ruta: string, opciones?: Opciones) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (ruta: string, opciones?: Opciones) => apiMock(ruta, opciones),
}))
vi.mock('@primeuix/themes', async (original) => ({
  ...(await original<typeof import('@primeuix/themes')>()),
  updatePreset: vi.fn<() => void>(),
}))

// jsdom no trae matchMedia (lo usa el Dialog de ConfirmarAccion).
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

const imagen = (n: number, principal = false): ImagenProducto => ({
  id: `i${n}`,
  imagenClave: `productos/i${n}`,
  textoAlternativo: `Pinzas vista ${n}`,
  orden: n,
  esPrincipal: principal,
  ancho: 1000,
  alto: 1000,
})
const DOS = [imagen(1, true), imagen(2)]

/** PNG mínimo (solo la firma); las dimensiones las da `leerDimensiones`. */
const png = () =>
  new File(
    [new Uint8Array([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0, 0, 0, 13])],
    'foto.png',
    { type: 'image/png' },
  )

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
      this.onload?.()
    }
  }
  vi.stubGlobal('XMLHttpRequest', Xhr)
  return enviados
}

function montar(imagenes: ImagenProducto[] = DOS) {
  return mount(GaleriaProducto, {
    attachTo: document.body,
    props: {
      productoId: 'p1',
      imagenes,
      leerDimensiones: async () => ({ ancho: 1000, alto: 1000 }),
    },
    global: { plugins: [[PrimeVue, primeVueOptions]] },
  })
}
type Galeria = ReturnType<typeof montar>

async function elegirArchivo(w: Galeria, dentro: string) {
  const input = w.get(`${dentro} [data-testid="archivo"]`)
  Object.defineProperty(input.element, 'files', { value: [png()], configurable: true })
  await input.trigger('change')
  await flushPromises()
}

const ultimasImagenes = (w: Galeria) =>
  (w.emitted('imagenes') ?? []).slice(-1)[0]?.[0] as ImagenProducto[]
const confirmar = () =>
  document.querySelector<HTMLButtonElement>('[data-testid="confirmar-accion-boton"]')!.click()

enableAutoUnmount(afterEach)

describe('Galería del producto (ADM-024)', () => {
  beforeEach(() => {
    document.body.innerHTML = ''
    apiMock.mockReset()
  })
  afterEach(() => vi.unstubAllGlobals())

  it('lista las imágenes en orden, marca la principal y muestra el conteo', () => {
    const w = montar()
    expect(w.get('[data-testid="conteo-imagenes"]').text()).toContain('2 de 5 imágenes')
    const items = w.findAll('[data-testid="lista-imagenes"] > li')
    expect(items.map((i) => i.attributes('data-testid'))).toEqual(['imagen-i1', 'imagen-i2'])
    expect(w.find('[data-testid="imagen-i1"] [data-testid="principal"]').exists()).toBe(true)
    expect(w.find('[data-testid="imagen-i1"] [data-testid="marcar-principal"]').exists()).toBe(
      false,
    )
    expect(w.get('[data-testid="imagen-i2"] img').attributes('alt')).toBe('Pinzas vista 2')
  })

  it('agrega una imagen con su texto alternativo (multipart archivo + alt)', async () => {
    const enviados = xhrFalso(201, imagen(3))
    const w = montar()
    await w.get('[data-testid="agregar-imagen"]').trigger('click')
    await w.get('[data-testid="alt-nueva"]').setValue('Pinzas vista 3')
    expect(w.get('[data-testid="contador-alt-nueva"]').text()).toBe('14/150')

    await elegirArchivo(w, '[data-testid="nueva-imagen"]')

    expect(enviados).toHaveLength(1)
    expect(enviados[0]!.metodo).toBe('POST')
    expect(enviados[0]!.ruta).toBe('/api/admin/products/p1/images')
    expect(enviados[0]!.datos.get('alt')).toBe('Pinzas vista 3')
    expect(enviados[0]!.datos.get('archivo')).toBeInstanceOf(File)
    expect(ultimasImagenes(w).map((i) => i.id)).toEqual(['i1', 'i2', 'i3'])
    expect(w.get('[data-testid="exito-galeria"]').text()).toBe('Agregamos la imagen.')
    expect(w.find('[data-testid="nueva-imagen"]').exists()).toBe(false)
  })

  it('sin texto alternativo no sube el archivo y lo explica junto al campo', async () => {
    const enviados = xhrFalso(201, imagen(3))
    const w = montar()
    await w.get('[data-testid="agregar-imagen"]').trigger('click')
    await elegirArchivo(w, '[data-testid="nueva-imagen"]')

    expect(enviados).toHaveLength(0)
    expect(w.get('[data-testid="error-alt-nueva"]').text()).toContain(
      'Escribe el texto alternativo',
    )
    expect(document.activeElement?.id).toBe('alt-nueva-imagen')
  })

  it('si la API rechaza el alt, el error va junto al alt', async () => {
    xhrFalso(400, { errors: { alt: ['El texto alternativo debe tener de 5 a 150 caracteres.'] } })
    const w = montar()
    await w.get('[data-testid="agregar-imagen"]').trigger('click')
    await w.get('[data-testid="alt-nueva"]').setValue('Pinzas')
    await elegirArchivo(w, '[data-testid="nueva-imagen"]')

    expect(w.get('[data-testid="error-alt-nueva"]').text()).toContain('de 5 a 150')
    expect(w.emitted('imagenes')).toBeUndefined()
  })

  it('un archivo angosto se rechaza antes de subir', async () => {
    const enviados = xhrFalso(201, imagen(3))
    const w = mount(GaleriaProducto, {
      attachTo: document.body,
      props: {
        productoId: 'p1',
        imagenes: DOS,
        leerDimensiones: async () => ({ ancho: 640, alto: 480 }),
      },
      global: { plugins: [[PrimeVue, primeVueOptions]] },
    })
    await w.get('[data-testid="agregar-imagen"]').trigger('click')
    await w.get('[data-testid="alt-nueva"]').setValue('Pinzas vista 3')
    await elegirArchivo(w, '[data-testid="nueva-imagen"]')

    expect(enviados).toHaveLength(0)
    expect(w.get('[data-testid="error-imagen"]').text()).toContain('al menos 800 px')
  })

  it('con 5 imágenes "Agregar" se deshabilita y explica por qué', () => {
    const w = montar([1, 2, 3, 4, 5].map((n) => imagen(n, n === 1)))
    const agregar = w.get('[data-testid="agregar-imagen"]')
    expect(agregar.attributes('disabled')).toBeDefined()
    expect(agregar.attributes('aria-describedby')).toBe('galeria-limite')
    expect(w.get('#galeria-limite').text()).toContain('Ya tiene 5 imágenes, el máximo')
  })

  it('marca otra imagen como principal', async () => {
    apiMock.mockResolvedValue({ ...imagen(2), esPrincipal: true })
    const w = montar()
    await w.get('[data-testid="imagen-i2"] [data-testid="marcar-principal"]').trigger('click')
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/products/p1/images/i2', {
      method: 'PUT',
      body: { alt: null, esPrincipal: true },
    })
    expect(w.find('[data-testid="imagen-i2"] [data-testid="principal"]').exists()).toBe(true)
    expect(w.find('[data-testid="imagen-i1"] [data-testid="principal"]').exists()).toBe(false)
    expect(
      ultimasImagenes(w)
        .filter((i) => i.esPrincipal)
        .map((i) => i.id),
    ).toEqual(['i2'])
  })

  it('edita el texto alternativo; uno muy corto se rechaza sin llamar a la API', async () => {
    const w = montar()
    const alt = w.get('[data-testid="imagen-i2"] [data-testid="alt"]')
    await alt.setValue('Pin')
    await w.get('[data-testid="imagen-i2"] form').trigger('submit')
    await flushPromises()
    expect(w.get('[data-testid="imagen-i2"] [data-testid="error-alt"]').text()).toContain(
      'de 5 a 150 caracteres',
    )
    expect(apiMock).not.toHaveBeenCalled()

    apiMock.mockResolvedValue({ ...imagen(2), textoAlternativo: 'Pinzas abiertas' })
    await alt.setValue('Pinzas abiertas')
    await w.get('[data-testid="imagen-i2"] form').trigger('submit')
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith('/products/p1/images/i2', {
      method: 'PUT',
      body: { alt: 'Pinzas abiertas', esPrincipal: false },
    })
    expect(w.find('[data-testid="imagen-i2"] [data-testid="error-alt"]').exists()).toBe(false)
    expect(ultimasImagenes(w)[1]!.textoAlternativo).toBe('Pinzas abiertas')
  })

  it('reemplaza el archivo con PUT …/archivo y conserva alt y orden', async () => {
    const enviados = xhrFalso(200, { ...imagen(2), imagenClave: 'productos/i2-nueva' })
    const w = montar()
    await w.get('[data-testid="imagen-i2"] [data-testid="reemplazar"]').trigger('click')
    await elegirArchivo(w, '[data-testid="imagen-i2"]')

    expect(enviados[0]!.metodo).toBe('PUT')
    expect(enviados[0]!.ruta).toBe('/api/admin/products/p1/images/i2/archivo')
    expect(enviados[0]!.datos.get('alt')).toBeNull()
    const i2 = ultimasImagenes(w)[1]!
    expect(i2).toMatchObject({ imagenClave: 'productos/i2-nueva', orden: 2 })
    expect(w.get('[data-testid="exito-galeria"]').text()).toContain('Reemplazamos el archivo')
  })

  it('reordena con los botones accesibles (PUT …/orden con todos los ids)', async () => {
    apiMock.mockResolvedValue([
      { ...imagen(2), orden: 1 },
      { ...imagen(1, true), orden: 2 },
    ])
    const w = montar()
    expect(w.get('[aria-label="Subir imagen 1"]').attributes('disabled')).toBeDefined()
    await w.get('[aria-label="Subir imagen 2"]').trigger('click')
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/products/p1/images/orden', {
      method: 'PUT',
      body: { ids: ['i2', 'i1'] },
    })
    const items = w.findAll('[data-testid="lista-imagenes"] > li')
    expect(items.map((i) => i.attributes('data-testid'))).toEqual(['imagen-i2', 'imagen-i1'])
  })

  it('reordena arrastrando', async () => {
    apiMock.mockImplementation(async (_r, o) =>
      (o!.body as { ids: string[] }).ids.map((id, n) => ({
        ...DOS.find((i) => i.id === id)!,
        orden: n + 1,
      })),
    )
    const w = montar()
    const [primera, segunda] = w.findAll('[data-testid="lista-imagenes"] > li')
    await primera!.trigger('dragstart', { dataTransfer: { setData: () => {}, effectAllowed: '' } })
    await segunda!.trigger('dragover', { dataTransfer: { dropEffect: '' } })
    await segunda!.trigger('drop')
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/products/p1/images/orden', {
      method: 'PUT',
      body: { ids: ['i2', 'i1'] },
    })
  })

  it('si falla el orden, regresa al orden anterior y muestra el error', async () => {
    apiMock.mockRejectedValue(
      new ApiError({ tipo: 'conflicto', status: 409, mensaje: 'Las imágenes cambiaron.' }),
    )
    const w = montar()
    await w.get('[aria-label="Bajar imagen 1"]').trigger('click')
    await flushPromises()

    const items = w.findAll('[data-testid="lista-imagenes"] > li')
    expect(items.map((i) => i.attributes('data-testid'))).toEqual(['imagen-i1', 'imagen-i2'])
    expect(w.get('[data-testid="error-galeria"]').text()).toContain('Las imágenes cambiaron.')
  })

  it('elimina una imagen después de confirmar', async () => {
    apiMock.mockResolvedValue(undefined)
    const w = montar()
    await w.get('[data-testid="imagen-i2"] [data-testid="eliminar-imagen"]').trigger('click')
    await flushPromises()
    expect(document.body.textContent).toContain('¿Eliminar esta imagen?')
    expect(apiMock).not.toHaveBeenCalled()

    confirmar()
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith('/products/p1/images/i2', { method: 'DELETE' })
    expect(ultimasImagenes(w).map((i) => i.id)).toEqual(['i1'])
    expect(w.get('[data-testid="conteo-imagenes"]').text()).toContain('1 de 5')
  })

  it('intentar borrar la principal explica que primero elija otra, sin llamar a la API', async () => {
    const w = montar()
    await w.get('[data-testid="imagen-i1"] [data-testid="eliminar-imagen"]').trigger('click')
    await flushPromises()

    expect(w.get('[data-testid="aviso-galeria"]').text()).toContain(
      'primero marca otra como principal',
    )
    expect(document.body.textContent).not.toContain('¿Eliminar esta imagen?')
    expect(apiMock).not.toHaveBeenCalled()
  })

  it('si la API responde 409 principal_requerida al borrar, lo explica', async () => {
    apiMock.mockRejectedValue(
      new ApiError({
        tipo: 'conflicto',
        status: 409,
        mensaje: 'El producto necesita una imagen principal.',
        code: 'principal_requerida',
      }),
    )
    const w = montar()
    await w.get('[data-testid="imagen-i2"] [data-testid="eliminar-imagen"]').trigger('click')
    await flushPromises()
    confirmar()
    await flushPromises()

    const aviso = w.get('[data-testid="aviso-galeria"]').text()
    expect(aviso).toContain('El producto necesita una imagen principal.')
    expect(aviso).toContain('primero marca otra como principal')
    expect(w.findAll('[data-testid="lista-imagenes"] > li')).toHaveLength(2)
  })
})
