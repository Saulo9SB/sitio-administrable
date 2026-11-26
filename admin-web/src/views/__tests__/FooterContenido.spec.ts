import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'

import { ApiError } from '@/api/http'
import { dominioCoincide } from '@/components/footer/redes'
import { primeVueOptions } from '@/plugins/primevue'
import FooterContenidoView from '../FooterContenidoView.vue'

const apiMock = vi.fn<(...args: unknown[]) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (...args: unknown[]) => apiMock(...args),
}))

// jsdom no trae matchMedia (lo usan algunos componentes de PrimeVue).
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
// Ni ResizeObserver (lo usa el Textarea de PrimeVue).
globalThis.ResizeObserver ??= class {
  observe() {}
  unobserve() {}
  disconnect() {}
} as unknown as typeof ResizeObserver

const modificado = { updatedAt: '2026-11-25T00:00:00Z', updatedBy: 'system' }
const FOOTER = {
  logoImageKey: null,
  logoAlt: null,
  tagline: 'Flores frescas',
  phone: '4771234567',
  email: null,
  address: null,
  mapsUrl: null,
  whatsappNumber: null,
  whatsappMessage: null,
  businessHours: null,
  copyrightName: 'Florería Rosa',
  privacyNotice: null,
  modificado,
}

const red = (id: string, network: string, url: string, sortOrder: number, extra = {}) => ({
  id,
  network,
  label: null,
  url,
  sortOrder,
  isVisible: true,
  avisos: [],
  ...extra,
})
const REDES = [
  red('r1', 'facebook', 'https://facebook.com/floreria', 1),
  red('r2', 'instagram', 'https://instagram.com/floreria', 2),
]

let redes: unknown[] = REDES

function responderCon(
  extra: (ruta: string, opciones?: { method?: string; body?: unknown }) => unknown = () =>
    undefined,
) {
  apiMock.mockImplementation(async (ruta, opciones) => {
    const propia = extra(ruta as string, opciones as { method?: string })
    if (propia instanceof Error) throw propia
    if (propia !== undefined) return propia
    if (ruta === '/footer') return FOOTER
    if (ruta === '/footer/social-links') return redes
    return {}
  })
}

const PNG = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0, 0, 0, 13]
const png = () => new File([new Uint8Array(PNG)], 'logo.png', { type: 'image/png' })
const leerDimensiones = () => Promise.resolve({ ancho: 400, alto: 120 })

/** XMLHttpRequest falso: responde `status` y `cuerpo` y guarda lo enviado. */
function xhrFalso(status: number, cuerpo: unknown) {
  const enviados: { metodo: string; ruta: string; datos: FormData }[] = []
  class Xhr {
    upload: { onprogress?: () => void } = {}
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

async function montar() {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/', component: FooterContenidoView, props: { leerDimensiones } }],
  })
  await router.push('/')
  const wrapper = mount(RouterView, {
    attachTo: document.body,
    global: { plugins: [[PrimeVue, primeVueOptions], router] },
  })
  await flushPromises()
  return wrapper
}

const en = <T extends Element = HTMLElement>(selector: string) =>
  document.querySelector<T>(selector)

async function escribir(selector: string, valor: string) {
  const input = en<HTMLInputElement>(selector)!
  input.value = valor
  input.dispatchEvent(new Event('input'))
  await flushPromises()
}

enableAutoUnmount(afterEach)

describe('Footer: editor con redes y vista previa (ADM-018)', () => {
  beforeEach(() => {
    document.body.innerHTML = ''
    apiMock.mockReset()
    redes = REDES
    responderCon()
  })
  afterEach(() => vi.unstubAllGlobals())

  it('carga footer y redes; la vista previa sigue lo que se escribe', async () => {
    const wrapper = await montar()

    expect(apiMock).toHaveBeenCalledWith('/footer')
    expect(apiMock).toHaveBeenCalledWith('/footer/social-links')
    expect(wrapper.get('[data-testid="previa-frase"]').text()).toBe('Flores frescas')
    expect(wrapper.get('[data-testid="previa-telefono"]').text()).toBe('477 123 4567')
    expect(wrapper.findAll('[data-testid="previa-redes"] li')).toHaveLength(2)
    expect(wrapper.get('[data-testid="previa-copy"]').text()).toContain('Florería Rosa')
    expect(wrapper.find('[data-testid="previa-aviso"]').exists()).toBe(false)

    await wrapper.get('[data-testid="tagline"]').setValue('Rosas a domicilio')
    await wrapper.get('[data-testid="businessHours"]').setValue('L a S de 9 a 19 h')
    await wrapper.get('[data-testid="privacyNotice"]').setValue('Tus datos se usan para…')

    expect(wrapper.get('[data-testid="previa-frase"]').text()).toBe('Rosas a domicilio')
    expect(wrapper.get('[data-testid="previa-horario"]').text()).toBe('L a S de 9 a 19 h')
    expect(wrapper.get('[data-testid="previa-aviso"]').text()).toBe('Aviso de privacidad')
  })

  it('guarda los campos fijos con PUT /footer (vacío = null)', async () => {
    const wrapper = await montar()
    apiMock.mockResolvedValueOnce({ ...FOOTER, email: 'hola@floreria.mx' })
    await wrapper.get('[data-testid="email"]').setValue(' hola@floreria.mx ')
    await wrapper.get('[data-testid="tagline"]').setValue('')

    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/footer', {
      method: 'PUT',
      body: expect.objectContaining({
        email: 'hola@floreria.mx',
        tagline: null,
        phone: '4771234567',
        privacyNotice: null,
      }),
    })
    expect(wrapper.find('[data-testid="exito"]').exists()).toBe(true)
  })

  it('valida en el navegador y pone cada error junto a su campo sin llamar a la API', async () => {
    const wrapper = await montar()
    await wrapper.get('[data-testid="phone"]').setValue('477 123')
    await wrapper.get('[data-testid="mapsUrl"]').setValue('http://maps.google.com')
    await wrapper.get('[data-testid="whatsappMessage"]').setValue('Hola')

    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(wrapper.get('[data-testid="error-phone"]').text()).toBe(
      'El teléfono debe tener 10 dígitos.',
    )
    expect(wrapper.get('[data-testid="error-mapsUrl"]').text()).toBe(
      'Debe ser una dirección que empiece con https://.',
    )
    expect(wrapper.get('[data-testid="error-whatsappMessage"]').text()).toBe(
      'El mensaje de WhatsApp necesita un número.',
    )
    expect(wrapper.get('[data-testid="resumen-errores"]').text()).toContain('Teléfono')
    expect(apiMock).not.toHaveBeenCalledWith('/footer', expect.objectContaining({ method: 'PUT' }))
  })

  it('un 400 del PUT pone el error junto a su campo y en el resumen', async () => {
    const wrapper = await montar()
    responderCon((ruta, opciones) =>
      ruta === '/footer' && opciones?.method === 'PUT'
        ? new ApiError({
            tipo: 'validacion',
            status: 400,
            mensaje: 'Hay datos por corregir.',
            campos: { email: ['El correo no es válido.'] },
          })
        : undefined,
    )
    await wrapper.get('[data-testid="email"]').setValue('hola@floreria')

    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(wrapper.get('[data-testid="error-email"]').text()).toBe('El correo no es válido.')
    expect(wrapper.get('[data-testid="resumen-errores"]').text()).toContain('Correo')
  })

  it('sube el logo con PUT /footer/logo (archivo + alt) y aparece en la vista previa', async () => {
    const enviados = xhrFalso(200, {
      clave: 'footer/logo/0193.svg',
      alt: 'Logo de Florería Rosa',
      formato: 'svg',
    })
    const wrapper = await montar()
    await wrapper.get('[data-testid="alt-logo"]').setValue('Logo de Florería Rosa')

    const input = wrapper.get('[data-testid="archivo"]')
    Object.defineProperty(input.element, 'files', { value: [png()], configurable: true })
    await input.trigger('change')
    await flushPromises()

    expect(enviados).toHaveLength(1)
    expect(enviados[0]!.metodo).toBe('PUT')
    expect(enviados[0]!.ruta).toBe('/api/admin/footer/logo')
    expect(enviados[0]!.datos.get('alt')).toBe('Logo de Florería Rosa')
    expect(enviados[0]!.datos.get('archivo')).toBeInstanceOf(File)
    const logo = wrapper.get('[data-testid="previa-logo"]')
    expect(logo.attributes('src')).toContain('footer/logo/0193.svg')
    expect(logo.attributes('alt')).toBe('Logo de Florería Rosa')
  })

  it('sin alt el logo no se sube y el error va junto al alt', async () => {
    const enviados = xhrFalso(200, {})
    const wrapper = await montar()

    const input = wrapper.get('[data-testid="archivo"]')
    Object.defineProperty(input.element, 'files', { value: [png()], configurable: true })
    await input.trigger('change')
    await flushPromises()

    expect(enviados).toHaveLength(0)
    expect(wrapper.get('[data-testid="error-alt-logo"]').text()).toBe(
      'El texto alternativo es obligatorio.',
    )
  })

  it('agrega una red con POST y advierte si la URL no es del dominio de la red, sin bloquear', async () => {
    const wrapper = await montar()
    await wrapper.get('[data-testid="agregar-red"]').trigger('click')
    await flushPromises()

    // Facebook e Instagram ya están: solo "otra" puede repetirse.
    expect(en<HTMLInputElement>('#red-facebook')!.disabled).toBe(true)
    expect(en<HTMLInputElement>('#red-otra')!.disabled).toBe(false)

    en<HTMLInputElement>('#red-youtube')!.click()
    await flushPromises()
    await escribir('[data-testid="campo-url"]', 'https://instagram.com/floreria')
    expect(en('[data-testid="aviso-dominio"]')?.textContent).toContain('no parece de YouTube')

    await escribir('[data-testid="campo-url"]', 'https://www.youtube.com/@floreria')
    expect(en('[data-testid="aviso-dominio"]')).toBeNull()

    await escribir('[data-testid="campo-url"]', 'https://instagram.com/floreria')
    responderCon((ruta, opciones) =>
      ruta === '/footer/social-links' && opciones?.method === 'POST'
        ? red('r3', 'youtube', 'https://instagram.com/floreria', 3, {
            avisos: ['dominio_no_coincide'],
          })
        : undefined,
    )
    en<HTMLButtonElement>('[data-testid="guardar-red"]')!.click()
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/footer/social-links', {
      method: 'POST',
      body: {
        network: 'youtube',
        url: 'https://instagram.com/floreria',
        label: null,
        isVisible: true,
      },
    })
    expect(wrapper.get('[data-testid="aviso-redes"]').text()).toContain('no parece de esa red')
  })

  it('marca en la lista las redes cuya URL no es de su dominio', async () => {
    redes = [...REDES, red('r3', 'instagram', 'https://example.com/flor', 3)]
    const wrapper = await montar()

    expect(wrapper.find('[data-testid="aviso-dominio-r1"]').exists()).toBe(false)
    expect(wrapper.get('[data-testid="aviso-dominio-r3"]').text()).toContain(
      'No parece de Instagram',
    )
  })

  it('"otra" pide etiqueta junto al campo', async () => {
    const wrapper = await montar()
    await wrapper.get('[data-testid="agregar-red"]').trigger('click')
    await flushPromises()
    en<HTMLInputElement>('#red-otra')!.click()
    await flushPromises()
    await escribir('[data-testid="campo-url"]', 'https://mi-blog.mx')

    en<HTMLButtonElement>('[data-testid="guardar-red"]')!.click()
    await flushPromises()

    expect(en('[data-testid="error-label"]')?.textContent).toBe(
      'La red "otra" necesita una etiqueta.',
    )
    expect(en('[data-testid="aviso-dominio"]')).toBeNull()
    expect(apiMock).not.toHaveBeenCalledWith(
      '/footer/social-links',
      expect.objectContaining({ method: 'POST' }),
    )
  })

  it('con 10 redes "Agregar red" está deshabilitado y explica por qué (la 11.ª es imposible)', async () => {
    redes = Array.from({ length: 10 }, (_, i) =>
      red(`r${i}`, 'otra', `https://sitio${i}.mx`, i + 1, { label: `Sitio ${i}` }),
    )
    const wrapper = await montar()

    const agregar = wrapper.get('[data-testid="agregar-red"]')
    expect(agregar.attributes('disabled')).toBeDefined()
    expect(agregar.attributes('aria-describedby')).toBe('limite-redes')
    expect(wrapper.get('#limite-redes').text()).toContain('máximo de 10 redes')

    await agregar.trigger('click')
    await flushPromises()
    expect(en('[data-testid="guardar-red"]')).toBeNull()
  })

  it('con 9 redes aún se puede agregar', async () => {
    redes = Array.from({ length: 9 }, (_, i) =>
      red(`r${i}`, 'otra', `https://sitio${i}.mx`, i + 1, { label: `Sitio ${i}` }),
    )
    const wrapper = await montar()

    expect(wrapper.get('[data-testid="agregar-red"]').attributes('disabled')).toBeUndefined()
    expect(wrapper.get('#limite-redes').text()).toContain('9 de 10')
  })

  it('subir/bajar guarda el orden completo con PUT /footer/social-links/order', async () => {
    const wrapper = await montar()
    expect(wrapper.get('[data-testid="subir-r1"]').attributes('disabled')).toBeDefined()
    expect(wrapper.get('[data-testid="bajar-r2"]').attributes('disabled')).toBeDefined()
    responderCon((ruta) =>
      ruta === '/footer/social-links/order' ? [{ ...REDES[1] }, { ...REDES[0] }] : undefined,
    )

    await wrapper.get('[data-testid="bajar-r1"]').trigger('click')
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/footer/social-links/order', {
      method: 'PUT',
      body: { ids: ['r2', 'r1'] },
    })
    const iconos = wrapper.findAll('[data-testid="previa-redes"] li i')
    expect(iconos[0]!.classes()).toContain('pi-instagram')
  })

  it('edita con PUT (sin cambiar la red) y elimina con confirmación', async () => {
    const wrapper = await montar()
    await wrapper.get('[data-testid="editar-r2"]').trigger('click')
    await flushPromises()
    expect(en<HTMLInputElement>('#red-instagram')!.checked).toBe(true)
    expect(en<HTMLInputElement>('#red-instagram')!.disabled).toBe(true)

    await escribir('[data-testid="campo-url"]', 'https://instagram.com/rosa')
    en<HTMLButtonElement>('[data-testid="guardar-red"]')!.click()
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith('/footer/social-links/r2', {
      method: 'PUT',
      body: { url: 'https://instagram.com/rosa', label: null, isVisible: true },
    })

    await wrapper.get('[data-testid="eliminar-r1"]').trigger('click')
    await flushPromises()
    const confirmar = [...document.body.querySelectorAll('button')].find(
      (b) => b.textContent?.trim() === 'Eliminar red',
    )!
    confirmar.click()
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith('/footer/social-links/r1', { method: 'DELETE' })
  })

  it('un 409 red_duplicada aparece junto a la red', async () => {
    const wrapper = await montar()
    responderCon((ruta, opciones) =>
      ruta === '/footer/social-links' && opciones?.method === 'POST'
        ? new ApiError({
            tipo: 'conflicto',
            status: 409,
            mensaje: 'Esa red social ya está en el footer; solo "otra" se puede repetir.',
            code: 'red_duplicada',
          })
        : undefined,
    )
    await wrapper.get('[data-testid="agregar-red"]').trigger('click')
    await flushPromises()
    await escribir('[data-testid="campo-url"]', 'https://tiktok.com/@flor')

    en<HTMLButtonElement>('[data-testid="guardar-red"]')!.click()
    await flushPromises()

    expect(en('[data-testid="error-network"]')?.textContent).toContain('ya está en el footer')
  })
})

describe('dominioCoincide (misma regla que Redes.DominioCoincide de la API)', () => {
  it.each([
    ['instagram', 'https://instagram.com/flor', true],
    ['instagram', 'https://www.instagram.com/flor', true],
    ['instagram', 'https://instagr.am/flor', true],
    ['instagram', 'https://facebook.com/flor', false],
    ['instagram', 'https://notinstagram.com/flor', false],
    ['x', 'https://twitter.com/flor', true],
    ['facebook', 'no es url', false],
    ['otra', 'https://cualquiera.mx', true],
  ])('%s + %s → %s', (red, url, esperado) => {
    expect(dominioCoincide(red, url)).toBe(esperado)
  })
})
